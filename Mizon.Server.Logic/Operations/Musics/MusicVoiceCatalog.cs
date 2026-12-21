using System.Data;
using System.Security.Cryptography;

namespace Mizon.Server.Logic.Operations.Musics;

/// <summary>Development catalog operations for verified media prepared by an offline voice worker.</summary>
public sealed class MusicVoiceCatalog(MizonDatabaseContext database)
{
    public async Task<Guid> AttachSourceAsync(Guid musicId, string original, TimeSpan duration,
        string? vocals, string? instrumental, CancellationToken token)
    {
        if (duration <= TimeSpan.Zero || (vocals is null) != (instrumental is null))
            throw new ArgumentException("Supply an original and either both stems or neither.");
        var mainMedia = await CreateMediaAsync(original, token);
        var vocalMedia = vocals is null ? null : await CreateMediaAsync(vocals, token);
        var backingMedia = instrumental is null ? null : await CreateMediaAsync(instrumental, token);

        await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var music = await database.Musics
            .Include(item => item.MusicFiles).ThenInclude(file => file.Media)
            .Include(item => item.MusicFiles).ThenInclude(file => file.MusicFileStems)
            .SingleAsync(item => item.PublicId == musicId, token);
        var file = music.MusicFiles.OrderBy(item => item.Id).FirstOrDefault();
        if (file is null)
        {
            file = new MusicFile { Media = mainMedia, Duration = duration };
            music.MusicFiles.Add(file);
        }
        else if (file.Media!.FileHash != mainMedia.FileHash)
        {
            throw new InvalidOperationException("The source track already has a different recording.");
        }

        if (vocalMedia is not null && backingMedia is not null)
        {
            if (vocalMedia.FileHash == backingMedia.FileHash)
                throw new InvalidDataException("Vocal and instrumental files are identical.");
            await AttachStemAsync(file, "Vocals", vocalMedia, token);
            await AttachStemAsync(file, "Instrumental", backingMedia, token);
        }
        music.IsActive = true;
        await database.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return file.PublicId;
    }

    public async Task<Guid> RegisterTrainingSourceAsync(Guid referenceMusicId, string title, string persianTitle,
        string original, string vocals, TimeSpan duration, CancellationToken token)
    {
        if (referenceMusicId == Guid.Empty || string.IsNullOrWhiteSpace(title) || title.Length > 120 ||
            string.IsNullOrWhiteSpace(persianTitle) || persianTitle.Length > 120 || duration <= TimeSpan.Zero)
            throw new ArgumentException("Supply a verified single-singer reference, title and full audio.");
        var mainMedia = await CreateMediaAsync(original, token);
        var vocalMedia = await CreateMediaAsync(vocals, token);
        if (mainMedia.FileHash == vocalMedia.FileHash) throw new InvalidDataException("A separated vocal is required.");
        await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var singerId = await database.MusicContributors.Where(credit => credit.Music!.PublicId == referenceMusicId)
            .Where(credit => credit.MusicContributorTypeId == MusicTabMusicResponseFactory.LeadVocal ||
                credit.MusicContributorTypeId == MusicTabMusicResponseFactory.FeaturedVocal)
            .Select(credit => credit.PersonId).Distinct().SingleAsync(token);
        var vocalsType = await database.MusicFileStemTypes.SingleAsync(type => type.Title == "Vocals", token);
        var target = await database.Musics
            .Include(music => music.MusicFiles).ThenInclude(file => file.Media)
            .Include(music => music.MusicFiles).ThenInclude(file => file.MusicFileStems)
            .Where(music => music.Title == title || music.PersianTitle == persianTitle)
            .SingleOrDefaultAsync(music => music.MusicContributors.Any(credit => credit.PersonId == singerId), token);
        if (target is null)
        {
            target = new Music
            {
                Title = title, PersianTitle = persianTitle, IsActive = false,
                MusicContributors = [new() { PersonId = singerId, MusicContributorTypeId = MusicTabMusicResponseFactory.LeadVocal }]
            };
            database.Musics.Add(target);
        }

        if (await database.MusicContributors.Where(credit => credit.MusicId == target.Id)
            .AnyAsync(credit => credit.PersonId != singerId && (credit.MusicContributorTypeId == MusicTabMusicResponseFactory.LeadVocal ||
                credit.MusicContributorTypeId == MusicTabMusicResponseFactory.FeaturedVocal), token))
            throw new InvalidOperationException("The selected source has multiple credited singers.");

        var file = target.MusicFiles.OrderBy(item => item.Id).FirstOrDefault();
        if (file is null)
        {
            file = new MusicFile { Media = mainMedia, Duration = duration };
            target.MusicFiles.Add(file);
        }
        else if (file.Media!.FileHash != mainMedia.FileHash)
        {
            throw new InvalidOperationException("The training title already contains a different recording.");
        }

        await AttachStemAsync(file, "Vocals", vocalMedia, token);
        await database.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return file.MusicFileStems.Single(stem => stem.MusicFileStemTypeId == vocalsType.Id).PublicId;
    }


    public async Task<Guid> RegisterArtistAsync(string name, string latinName, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 64 ||
            string.IsNullOrWhiteSpace(latinName) || latinName.Length > 64)
            throw new ArgumentException("Supply valid artist names.");

        await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var person = await database.Persons.SingleOrDefaultAsync(item =>
            item.FirstName == name || item.FirstName == latinName || item.LastName == name || item.LastName == latinName, token);
        if (person is null)
        {
            person = new Person { FirstName = name, LastName = string.Empty };
            database.Persons.Add(person);
            await database.SaveChangesAsync(token);
        }
        await transaction.CommitAsync(token);
        return person.PublicId;
    }

    public Task<Guid> RegisterExternalModelAsync(Guid personId, string name, int version,
        string modelPath, string? indexPath, CancellationToken token) =>
        RegisterModelCoreAsync(personId, name, version, modelPath, indexPath, [], token);

    public Task<Guid> RegisterModelAsync(Guid personId, string name, int version, string modelPath, string? indexPath,
        IReadOnlyList<Guid> vocalStemIds, CancellationToken token)
    {
        if (vocalStemIds.Count == 0) throw new ArgumentException("Supply distinct whole-vocal inputs.");
        return RegisterModelCoreAsync(personId, name, version, modelPath, indexPath, vocalStemIds, token);
    }

    private async Task<Guid> RegisterModelCoreAsync(Guid personId, string name, int version, string modelPath, string? indexPath,
        IReadOnlyList<Guid> vocalStemIds, CancellationToken token)
    {
        if (personId == Guid.Empty || string.IsNullOrWhiteSpace(name) || name.Length > 100 || version < 1 ||
            vocalStemIds.Distinct().Count() != vocalStemIds.Count)
            throw new ArgumentException("Supply a person, a positive model version and distinct whole-vocal inputs.");
        var modelMedia = await CreateMediaAsync(modelPath, token);
        var indexMedia = indexPath is null ? null : await CreateMediaAsync(indexPath, token);
        await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var person = await database.Persons.SingleAsync(item => item.PublicId == personId, token);
        var stems = await database.MusicFileStems.AsNoTracking()
            .Where(item => vocalStemIds.Contains(item.PublicId))
            .Where(item => !database.MusicVoiceVariants.Any(variant => variant.MusicFileId == item.MusicFileId))
            .Where(item => item.MusicFileStemType!.Title == "Vocals")
            .Where(item => item.MusicFile!.Music!.MusicContributors.Any(credit => credit.PersonId == person.Id &&
                (credit.MusicContributorTypeId == MusicTabMusicResponseFactory.LeadVocal ||
                 credit.MusicContributorTypeId == MusicTabMusicResponseFactory.FeaturedVocal)))
            .Where(item => !item.MusicFile!.Music!.MusicContributors.Any(credit => credit.PersonId != person.Id &&
                (credit.MusicContributorTypeId == MusicTabMusicResponseFactory.LeadVocal ||
                 credit.MusicContributorTypeId == MusicTabMusicResponseFactory.FeaturedVocal)))
            .Select(item => new { item.Id, item.MusicFile!.MusicId })
            .ToArrayAsync(token);
        if (stems.Length != vocalStemIds.Count || stems.Select(item => item.MusicId).Distinct().Count() != stems.Length)
            throw new InvalidOperationException("Training inputs must be unique songs with the target person as their only credited singer.");

        var model = await database.PersonVoiceModels.SingleOrDefaultAsync(item => item.PersonId == person.Id && item.Name == name, token);
        if (model is null)
        {
            model = new PersonVoiceModel { PersonId = person.Id, Name = name };
            database.PersonVoiceModels.Add(model);
        }
        else if (await database.PersonVoiceModelVersions.AnyAsync(item => item.PersonVoiceModelId == model.Id &&
            item.Version == version, token))
        {
            throw new InvalidOperationException("This model version already exists. Published versions are immutable.");
        }

        var savedVersion = new PersonVoiceModelVersion
        {
            PersonVoiceModel = model, Version = version, ModelMedia = modelMedia, IndexMedia = indexMedia
        };
        database.PersonVoiceModelVersions.Add(savedVersion);
        foreach (var stem in stems)
            database.PersonVoiceModelTrainingFiles.Add(new()
            {
                PersonVoiceModelVersion = savedVersion, MusicFileStemId = stem.Id
            });
        await database.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return savedVersion.PublicId;
    }

    public async Task<(Guid PublicId, string State)> ClaimVariantAsync(Guid musicId, Guid versionId, Guid sourceFileId,
        CancellationToken token)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var source = await database.MusicFiles
            .Include(file => file.MusicFileStems).ThenInclude(stem => stem.MusicFileStemType)
            .SingleAsync(file => file.PublicId == sourceFileId && file.Music!.PublicId == musicId && file.Music.IsActive, token);
        var version = await database.PersonVoiceModelVersions.Include(item => item.PersonVoiceModel)
            .SingleAsync(item => item.PublicId == versionId && item.ModelMediaId != null, token);
        var singerId = version.PersonVoiceModel!.PersonId;
        if (await database.MusicContributors.AnyAsync(credit => credit.MusicId == source.MusicId && credit.PersonId == singerId &&
            (credit.MusicContributorTypeId == MusicTabMusicResponseFactory.LeadVocal ||
             credit.MusicContributorTypeId == MusicTabMusicResponseFactory.FeaturedVocal), token))
            throw new InvalidOperationException("The requested voice already performs on this recording.");

        var variant = await database.MusicVoiceVariants.Include(item => item.MusicVoiceVariantStatusType)
            .SingleOrDefaultAsync(item => item.MusicId == source.MusicId && item.PersonVoiceModelVersionId == version.Id, token);
        if (variant?.MusicVoiceVariantStatusType?.Title is "Ready" or "Processing")
            return (variant.PublicId, variant.MusicVoiceVariantStatusType.Title);

        var processingId = await database.MusicVoiceVariantStatusTypes.Where(type => type.Title == "Processing")
            .Select(type => type.Id).SingleAsync(token);
        if (variant is null)
        {
            variant = new MusicVoiceVariant { MusicId = source.MusicId, PersonVoiceModelVersionId = version.Id };
            database.MusicVoiceVariants.Add(variant);
        }
        variant.SourceVocalMusicFileStemId = source.MusicFileStems.Single(stem => stem.MusicFileStemType!.Title == "Vocals").Id;
        variant.SourceInstrumentalMusicFileStemId = source.MusicFileStems.Single(stem => stem.MusicFileStemType!.Title == "Instrumental").Id;
        variant.MusicVoiceVariantStatusTypeId = processingId;
        await database.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return (variant.PublicId, "Claimed");
    }

    public async Task<Guid> FailVariantAsync(Guid variantId, CancellationToken token)
    {
        var failed = await database.MusicVoiceVariantStatusTypes.Where(type => type.Title == "Failed")
            .Select(type => type.Id).SingleAsync(token);
        await database.MusicVoiceVariants.Where(item => item.PublicId == variantId)
            .Where(item => item.MusicVoiceVariantStatusType!.Title == "Processing")
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.MusicVoiceVariantStatusTypeId, failed)
                .SetProperty(item => item.UpdateDateTime, DateTimeOffset.UtcNow), token);
        return variantId;
    }


    public async Task<Guid> PublishVariantAsync(Guid musicId, Guid versionId, Guid sourceFileId,
        string mixPath, string vocalsPath, TimeSpan duration, CancellationToken token)
    {
        if (duration <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(duration));
        var mix = await CreateMediaAsync(mixPath, token);
        var vocals = await CreateMediaAsync(vocalsPath, token);
        if (mix.FileHash == vocals.FileHash)
            throw new InvalidDataException("Mix and converted vocals are identical.");

        await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var source = await database.MusicFiles.Include(file => file.MusicFileStems).ThenInclude(stem => stem.MusicFileStemType)
            .SingleAsync(file => file.PublicId == sourceFileId && file.Music!.PublicId == musicId && file.Music.IsActive, token);
        if ((source.Duration - duration).Duration() > TimeSpan.FromMilliseconds(20))
            throw new InvalidDataException("The converted mix must match the source timeline.");
        var version = await database.PersonVoiceModelVersions.Include(item => item.PersonVoiceModel)
            .SingleAsync(item => item.PublicId == versionId && item.ModelMediaId != null, token);
        var singerId = version.PersonVoiceModel!.PersonId;
        if (await database.MusicContributors.AnyAsync(credit => credit.MusicId == source.MusicId && credit.PersonId == singerId &&
            (credit.MusicContributorTypeId == MusicTabMusicResponseFactory.LeadVocal ||
             credit.MusicContributorTypeId == MusicTabMusicResponseFactory.FeaturedVocal), token))
            throw new InvalidOperationException("The requested voice already performs on this recording.");

        var ready = await database.MusicVoiceVariantStatusTypes.SingleAsync(type => type.Title == "Ready", token);
        var variant = await database.MusicVoiceVariants.SingleOrDefaultAsync(
            item => item.MusicId == source.MusicId && item.PersonVoiceModelVersionId == version.Id, token);
        if (variant?.MusicVoiceVariantStatusTypeId == ready.Id && variant.MusicFileId is not null)
            return variant.PublicId;

        var originalVocals = source.MusicFileStems.Single(stem => stem.MusicFileStemType!.Title == "Vocals");
        var originalInstrumental = source.MusicFileStems.Single(stem => stem.MusicFileStemType!.Title == "Instrumental");
        var output = new MusicFile
        {
            MusicId = source.MusicId, Duration = source.Duration, Media = mix,
            MusicFileStems =
            [
                new() { MusicFileStemTypeId = originalVocals.MusicFileStemTypeId, Media = vocals },
                new() { MusicFileStemTypeId = originalInstrumental.MusicFileStemTypeId, MediaId = originalInstrumental.MediaId }
            ]
        };
        if (variant is null)
        {
            variant = new MusicVoiceVariant { MusicId = source.MusicId, PersonVoiceModelVersionId = version.Id };
            database.MusicVoiceVariants.Add(variant);
        }
        variant.SourceVocalMusicFileStemId = originalVocals.Id;
        variant.SourceInstrumentalMusicFileStemId = originalInstrumental.Id;
        variant.MusicVoiceVariantStatusTypeId = ready.Id;
        variant.MusicFile = output;
        await database.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return variant.PublicId;
    }

    private async Task AttachStemAsync(MusicFile file, string role, Media media, CancellationToken token)
    {
        var type = await database.MusicFileStemTypes.SingleAsync(item => item.Title == role, token);
        var existing = file.MusicFileStems.SingleOrDefault(stem => stem.MusicFileStemTypeId == type.Id);
        if (existing is null)
            file.MusicFileStems.Add(new() { MusicFileStemTypeId = type.Id, Media = media });
        else if (!await database.Medias.AnyAsync(item => item.Id == existing.MediaId && item.FileHash == media.FileHash, token))
            throw new InvalidOperationException($"The existing {role} stem belongs to a different file.");
    }

    private async Task<Media> CreateMediaAsync(string path, CancellationToken token)
    {
        var fullPath = Path.GetFullPath(path);
        await using var stream = File.OpenRead(fullPath);
        if (stream.Length == 0) throw new InvalidDataException("A media input is empty.");
        const int chunkSize = 262_144;
        var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, token));
        return new Media
        {
            StoragePath = new Uri(fullPath).AbsoluteUri, FileName = Path.GetFileName(fullPath),
            FileHash = hash, FileSize = stream.Length, ChunkSize = chunkSize,
            TotalChunks = checked((int)((stream.Length + chunkSize - 1) / chunkSize)),
            MediaKeyId = await database.MediaKeys.OrderBy(item => item.Id).Select(item => item.Id).FirstAsync(token),
            MediaEncryptionTypeId = await database.MediaEncryptionTypes.Where(item => item.Title == "None")
                .Select(item => item.Id).SingleAsync(token),
            MediaStorageTypeId = await database.MediaStorageTypes.Where(item => item.Title == "Local")
                .Select(item => item.Id).SingleAsync(token),
            EncryptionIV = RandomNumberGenerator.GetBytes(16)
        };
    }
}
