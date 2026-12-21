namespace Mizon.Server.Logic.Operations.Musics;

public sealed class MusicVoiceVariantsOperation(MizonDatabaseContext database)
    : IApiOperation<MusicInsightRequest, MusicVoiceVariantsResponse>
{
    public async Task<BaseApiResponse<MusicVoiceVariantsResponse>> HandleAsync(
        BaseApiRequest<MusicInsightRequest> request, RequestMetadata? metadata, CancellationToken cancellationToken)
    {
        var musicPublicId = request.Content!.MusicPublicId;
        var ready = database.MusicVoiceVariants.AsNoTracking()
            .Where(item => item.MusicVoiceVariantStatusType!.Title == "Ready")
            .Where(item => item.MusicFileId != null)
            .Where(item => item.MusicFile!.MusicId == item.MusicId);
        var track = await database.Musics.AsNoTracking()
            .Where(music => music.PublicId == musicPublicId)
            .Where(music => music.IsActive)
            .Select(music => new
            {
                Items = ready.Where(item => item.MusicId == music.Id)
                    .Where(item => !music.MusicContributors.Any(credit =>
                        credit.PersonId == item.PersonVoiceModelVersion!.PersonVoiceModel!.PersonId
                        && (credit.MusicContributorTypeId == MusicTabMusicResponseFactory.LeadVocal
                            || credit.MusicContributorTypeId == MusicTabMusicResponseFactory.FeaturedVocal)))
                    .Where(item => !ready.Any(other => other.MusicId == item.MusicId
                        && other.PersonVoiceModelVersion!.PersonVoiceModelId == item.PersonVoiceModelVersion!.PersonVoiceModelId
                        && other.PersonVoiceModelVersion.Version > item.PersonVoiceModelVersion.Version))
                    .OrderBy(item => item.PersonVoiceModelVersion!.PersonVoiceModel!.Name)
                    .ThenBy(item => item.Id)
                    .Select(item => new
                    {
                        item.PublicId,
                        VersionPublicId = item.PersonVoiceModelVersion!.PublicId,
                        PersonPublicId = item.PersonVoiceModelVersion.PersonVoiceModel!.Person!.PublicId,
                        item.PersonVoiceModelVersion.PersonVoiceModel.Name,
                        Mix = item.MusicFile!.Media!.PublicId,
                        Vocals = item.MusicFile.MusicFileStems.Where(stem => stem.MusicFileStemType!.Title == "Vocals")
                            .Select(stem => (Guid?)stem.Media!.PublicId).FirstOrDefault(),
                        Instrumental = item.MusicFile.MusicFileStems.Where(stem => stem.MusicFileStemType!.Title == "Instrumental")
                            .Select(stem => (Guid?)stem.Media!.PublicId).FirstOrDefault()
                    })
                    .Where(item => item.Vocals != null && item.Instrumental != null)
                    .Take(32).ToArray()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (track is null)
            return new() { Error = new() { Code = OperationErrorCodes.Musics.MusicNotFound } };

        return new()
        {
            Content = new(track.Items.Select(item => new MusicVoiceVariantItem(item.PublicId, item.VersionPublicId,
                item.PersonPublicId, item.Name, item.Mix == item.Vocals ? Guid.Empty : item.Mix,
                item.Vocals!.Value, item.Instrumental!.Value)).ToArray())
        };
    }
}
