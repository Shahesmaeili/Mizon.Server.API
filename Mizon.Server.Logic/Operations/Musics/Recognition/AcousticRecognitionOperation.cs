namespace Mizon.Server.Logic.Operations.Musics.Recognition;

public sealed class AcousticRecognitionOperation(AcousticIndex index, MizonDatabaseContext database)
{
    public AcousticIndex.Lease? OpenIndex() => index.Open();

    public async Task<IReadOnlyDictionary<int, CatalogTrack>> ResolveAsync(AcousticIndex.Lease lease,
        int[] fileIds, CancellationToken token)
    {
        var data = await database.MusicFiles.AsNoTracking()
            .Where(file => fileIds.Contains(file.Id) && file.Music!.IsActive)
            .Select(file => new
            {
                file.Id,
                file.Media!.FileHash,
                file.Duration,
                file.Music!.PublicId,
                file.Music.Title,
                file.Music.PersianTitle,
                Cover = file.Music.MusicCover == null ? (Guid?)null : file.Music.MusicCover.Media!.PublicId,
                Artist = file.Music.MusicContributors.Where(c => c.MusicContributorTypeId == MusicTabMusicResponseFactory.LeadVocal)
                    .OrderBy(c => c.Id).Select(c => c.Person!.FirstName + " " + c.Person.LastName).FirstOrDefault(),
            })
            .ToListAsync(token);
        var matches = new Dictionary<int, CatalogTrack>(data.Count);
        foreach (var row in data)
        {
            if (lease.GetFileHash(row.Id) is not { } expectedHash ||
                !string.Equals(expectedHash, row.FileHash, StringComparison.OrdinalIgnoreCase))
                continue;
            matches.Add(row.Id, new(row.PublicId, row.Title, row.PersianTitle, row.Cover, row.Artist,
                (int)Math.Clamp(row.Duration.TotalMilliseconds, 0, int.MaxValue)));
        }
        return matches;
    }

    public sealed record CatalogTrack(Guid PublicId, string Title, string? PersianTitle,
        Guid? Cover, string? Artist, int DurationMilliseconds)
    {
        public AcousticTrackMatch ToMatch(int position) =>
            new(PublicId, Title, PersianTitle, Cover, Artist, Math.Clamp(position, 0, DurationMilliseconds));
    }
}
