using System.Data;

namespace Mizon.Server.Logic.Operations.Musics;

public sealed class MusicFileStructureSeedOperation(MizonDatabaseContext database)
{
    private static readonly Guid ArezoomehPublicId = Guid.Parse("019b019c-811b-7953-8ffd-864d875a7b6e");
    private const string ArezoomehSha256 = "4f35cd674e547827263549d541d174c8a318057ba6dd1811a1aa910ac5123b2b";

    // all-in-one-infer 3.1.0, harmonix-all. Clamp the final 152460 ms frame to the 152451 ms source duration.
    private static readonly (string Tag, int Start, int End)[] ArezoomehSegments =
    [
        ("start", 0, 320),
        ("intro", 320, 27_060),
        ("verse", 27_060, 48_880),
        ("verse", 48_880, 68_520),
        ("chorus", 68_520, 89_250),
        ("chorus", 89_250, 106_700),
        ("chorus", 106_700, 119_790),
        ("chorus", 119_790, 136_150),
        ("outro", 136_150, 149_160),
        ("end", 149_160, 152_451)
    ];

    private static readonly Guid SafarPublicId = Guid.Parse("01a27ff9-b2cd-7765-a526-3e79b8ded2fc");
    private const string SafarSha256 = "cafe895a09185a85eff740cddda60bd6d60d036d0465fd5594febdf91969f627";

    // Harmonix-all output for the verified Safar master, clamped to its actual duration.
    private static readonly (string Tag, int Start, int End)[] SafarSegments =
    [
        ("start", 0, 230),
        ("verse", 230, 24040),
        ("verse", 24040, 46420),
        ("verse", 46420, 64490),
        ("start", 64490, 77570),
        ("intro", 77570, 105130),
        ("verse", 105130, 120380),
        ("verse", 120380, 136620),
        ("chorus", 136620, 152370),
        ("inst", 152370, 167630),
        ("verse", 167630, 183370),
        ("verse", 183370, 211420),
        ("chorus", 211420, 238980),
        ("inst", 238980, 264070),
        ("verse", 264070, 287680),
        ("chorus", 287680, 319670),
        ("chorus", 319670, 335410),
        ("chorus", 335410, 349190),
        ("outro", 349190, 370840),
        ("end", 370840, 376308)
    ];

    public Task<(Guid FilePublicId, int Stored, int Missing)> SeedSafarAsync(
        bool apply, CancellationToken cancellationToken) =>
        RunAsync(SafarPublicId, SafarSha256, SafarSegments, apply, cancellationToken);

    public Task<(Guid FilePublicId, int Stored, int Missing)> SeedArezoomehAsync(
        bool apply, CancellationToken cancellationToken) =>
        RunAsync(ArezoomehPublicId, ArezoomehSha256, ArezoomehSegments, apply, cancellationToken);

    private async Task<(Guid FilePublicId, int Stored, int Missing)> RunAsync(Guid musicId,
        string sourceSha256, (string Tag, int Start, int End)[] segments, bool apply, CancellationToken cancellationToken)
    {
        await using var transaction = apply
            ? await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            : null;

        var file = await database.MusicFiles.AsNoTracking()
            .Where(item => item.Music!.PublicId == musicId)
            .Where(item => item.Music!.IsActive)
            .Where(item => item.Media!.FileHash == sourceSha256)
            .Select(item => new { item.Id, item.PublicId, item.Duration })
            .SingleOrDefaultAsync(cancellationToken);

        if (file is null || Math.Round(file.Duration.TotalMilliseconds) != segments[^1].End)
            throw new InvalidOperationException("The verified audio master and duration are required for this seed.");

        var types = await database.MusicFileStructureTypes.AsNoTracking()
            .ToDictionaryAsync(item => item.Title, item => item.Id, StringComparer.Ordinal, cancellationToken);
        var expected = segments.Select(segment => (Type: types[segment.Tag], segment.Start, segment.End)).ToArray();
        var existing = await database.MusicFileStructures.AsNoTracking()
            .Where(item => item.MusicFileId == file.Id)
            .Select(item => new { item.MusicFileStructureTypeId, item.StartTimeInMilliseconds, item.EndTimeInMilliseconds })
            .ToListAsync(cancellationToken);
        var existingSegments = existing.Select(item => (item.MusicFileStructureTypeId, item.StartTimeInMilliseconds,
            item.EndTimeInMilliseconds)).ToHashSet();

        if (existingSegments.Except(expected).Any())
            throw new InvalidOperationException("Existing structure rows differ from this analysis. No rows were changed.");

        var missing = expected.Where(segment => !existingSegments.Contains(segment)).ToArray();
        if (transaction is null)
            return (file.PublicId, existing.Count, missing.Length);

        if (missing.Length != 0)
        {
            database.MusicFileStructures.AddRange(missing.Select(segment => new MusicFileStructure
            {
                MusicFileId = file.Id,
                MusicFileStructureTypeId = segment.Type,
                StartTimeInMilliseconds = segment.Start,
                EndTimeInMilliseconds = segment.End
            }));
            await database.SaveChangesAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return (file.PublicId, expected.Length, missing.Length);
    }
}
