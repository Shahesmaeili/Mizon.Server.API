using System.Data;

namespace Mizon.Server.Logic.Operations.Musics;

public sealed class ArezoomehMusicFileStructureSeedOperation(MizonDatabaseContext database)
{
    internal static readonly Guid MusicPublicId = Guid.Parse("019b019c-811b-7953-8ffd-864d875a7b6e");
    private const string SourceSha256 = "4f35cd674e547827263549d541d174c8a318057ba6dd1811a1aa910ac5123b2b";

    // all-in-one-infer 3.1.0, harmonix-all. Clamp the final 152460 ms frame to the 152451 ms source duration.
    private static readonly (string Tag, int Start, int End)[] Segments =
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

    public async Task<(Guid FilePublicId, int Stored, int Missing)> RunAsync(bool apply, CancellationToken cancellationToken)
    {
        await using var transaction = apply
            ? await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            : null;

        var file = await database.MusicFiles.AsNoTracking()
            .Where(item => item.Music!.PublicId == MusicPublicId)
            .Where(item => item.Music!.IsActive)
            .Where(item => item.Media!.FileHash == SourceSha256)
            .Select(item => new { item.Id, item.PublicId, item.Duration })
            .SingleOrDefaultAsync(cancellationToken);

        if (file is null || Math.Round(file.Duration.TotalMilliseconds) != Segments[^1].End)
            throw new InvalidOperationException("The verified Arezoomeh master and duration are required for this seed.");

        var types = await database.MusicFileStructureTypes.AsNoTracking()
            .ToDictionaryAsync(item => item.Title, item => item.Id, StringComparer.Ordinal, cancellationToken);
        var expected = Segments.Select(segment => (Type: types[segment.Tag], segment.Start, segment.End)).ToArray();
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
