namespace Mizon.Server.Logic.Operations.Musics;

public sealed class MusicSuggestionOperation(MizonDatabaseContext database)
    : IApiOperation<MusicSuggestionRequest, MusicSuggestionResponse>
{
    private const int BarCount = 48;

    public async Task<BaseApiResponse<MusicSuggestionResponse>> HandleAsync(BaseApiRequest<MusicSuggestionRequest> request,
        RequestMetadata? metadata, CancellationToken token)
    {
        var tracks = database.Musics.AsNoTracking().Where(track => track.IsActive)
            .Where(track => track.MusicFiles.Any(file => file.Duration > TimeSpan.Zero && file.Media!.FileSize > 0));
        var excluded = request.Content?.ExcludeMusicPublicId;

        var track = await SelectTrack(excluded.HasValue ? tracks.Where(track => track.PublicId != excluded.Value) : tracks)
            .FirstOrDefaultAsync(token);
        if (track is null && excluded.HasValue)
            track = await SelectTrack(tracks.Where(track => track.PublicId == excluded.Value)).FirstOrDefaultAsync(token);
        if (track is null) return new() { Error = new() { Code = OperationErrorCodes.Musics.MusicNotFound } };

        var file = await database.MusicFiles.AsNoTracking()
            .Where(file => file.MusicId == track.Id)
            .Where(file => file.Duration > TimeSpan.Zero && file.Media!.FileSize > 0)
            .OrderBy(file => file.Id)
            .Select(file => new { file.Id, file.Duration, MediaPublicId = file.Media!.PublicId })
            .FirstOrDefaultAsync(token);
        if (file is null) return new() { Error = new() { Code = OperationErrorCodes.Musics.MusicFileNotFound } };

        var people = await database.MusicContributors.AsNoTracking()
            .Where(credit => credit.MusicId == track.Id)
            .Select(credit => new { credit.PersonId, credit.Person!.FirstName, credit.Person.LastName })
            .Distinct().OrderBy(person => person.PersonId).Take(3).ToListAsync(token);
        var genre = await database.MusicGenres.AsNoTracking()
            .Where(genre => genre.MusicId == track.Id)
            .OrderBy(genre => genre.MusicGenreTypeId)
            .Select(genre => new { genre.MusicGenreType!.Title, genre.MusicGenreType.PersianTitle })
            .FirstOrDefaultAsync(token);

        var bucketSize = Math.Max(1, (int)Math.Ceiling(file.Duration.TotalMilliseconds / BarCount));
        var energy = await database.MusicFileWaveforms.AsNoTracking()
            .Where(row => row.MusicFileId == file.Id && row.OffsetInMilliseconds >= 0)
            .Where(row => row.OffsetInMilliseconds / bucketSize < BarCount)
            .GroupBy(row => row.OffsetInMilliseconds / bucketSize)
            // A single clipped sample can flatten a maximum-peak bucket.
            .Select(bucket => new { Index = bucket.Key, MeanSquare = bucket.Average(row => (double)row.RMS * row.RMS) })
            .ToListAsync(token);

        var bars = energy.Count == 0 ? [] : new float[BarCount];
        var loudestBucket = energy.Count == 0 ? 0 : energy.Max(bucket => bucket.MeanSquare);
        if (loudestBucket > 0)
        {
            foreach (var bucket in energy)
                bars[bucket.Index] = (float)Math.Sqrt(bucket.MeanSquare / loudestBucket);
        }

        return new()
        {
            Content = new()
            {
                MusicPublicId = track.PublicId, AudioMediaPublicId = file.MediaPublicId,
                Title = track.Title, PersianTitle = track.PersianTitle,
                CoverMediaPublicId = track.CoverMediaPublicId, Duration = file.Duration,
                Artist = people.Count == 0 ? null : string.Join(", ", people.Select(person => $"{person.FirstName} {person.LastName}".Trim())),
                GenreTitle = genre?.Title, PersianGenreTitle = genre?.PersianTitle, Waveform = bars
            }
        };
    }

    private static IQueryable<Track> SelectTrack(IQueryable<Music> tracks) =>
        tracks.OrderBy(_ => Guid.NewGuid()).Select(track => new Track(track.Id, track.PublicId, track.Title, track.PersianTitle,
            track.MusicCover == null ? null : track.MusicCover.Media!.PublicId));

    private sealed record Track(int Id, Guid PublicId, string Title, string? PersianTitle, Guid? CoverMediaPublicId);
}
