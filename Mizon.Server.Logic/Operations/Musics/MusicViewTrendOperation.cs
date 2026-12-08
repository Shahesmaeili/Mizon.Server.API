namespace Mizon.Server.Logic.Operations.Musics;

public sealed class MusicViewTrendOperation(MizonDatabaseContext database)
    : IApiOperation<MusicViewTrendRequest, MusicViewTrendResponse>
{
    public async Task<BaseApiResponse<MusicViewTrendResponse>> HandleAsync(BaseApiRequest<MusicViewTrendRequest> request,
        RequestMetadata? metadata, CancellationToken token)
    {
        var input = request.Content!;
        var period = input.Period!;
        var now = DateTimeOffset.UtcNow;
        var (start, _) = Window(period, now);
        var music = await database.Musics.AsNoTracking().Where(track => track.PublicId == input.MusicPublicId && track.IsActive)
            .Select(track => new
            {
                track.Id,
                Plays = track.MusicPlays.LongCount(play => play.CreateDateTime >= start && play.CreateDateTime <= now),
                Comments = track.MusicComments.LongCount(comment => comment.CreateDateTime >= start && comment.CreateDateTime <= now)
            }).FirstOrDefaultAsync(token);
        if (music is null)
            return new() { Error = new() { Code = OperationErrorCodes.Musics.MusicNotFound } };

        var history = await ReadHistoryAsync(database, music.Id, period, now, token);
        return new() { Content = new(period, history.Buckets, history.Total, music.Plays, music.Comments, now) };
    }

    internal static async Task<MusicViewHistoryResponse> ReadHistoryAsync(MizonDatabaseContext database, int musicId,
        string period, DateTimeOffset now, CancellationToken token)
    {
        var (start, count) = Window(period, now);
        var views = database.MusicViews.AsNoTracking().Where(view => view.MusicId == musicId);
        var rows = await CountBuckets(views, period, start, now).ToListAsync(token);
        return FillBuckets(rows, period, start, count, now);
    }

    internal static async Task<MusicViewHistoryResponse?> ReadActiveTrackHistoryAsync(MizonDatabaseContext database,
        Guid publicId, string period, DateTimeOffset now, CancellationToken token)
    {
        var (start, count) = Window(period, now);
        var tracks = MusicInsightTracks.Active(database, publicId).Select(track => track.Id);
        // Keep the dated aggregation scoped to this track. A left join returns
        // one empty row for an existing track without views and none if it is missing.
        var views = database.MusicViews.AsNoTracking().Where(view => tracks.Contains(view.MusicId));
        var counts = CountBuckets(views, period, start, now);
        var rows = await tracks.LeftJoin(counts, id => id, bucket => bucket.MusicId,
                (id, bucket) => new HistoryBucket { MusicId = id, Index = bucket!.Index, Views = bucket.Views })
            .ToListAsync(token);
        return rows.Count == 0 ? null : FillBuckets(rows, period, start, count, now);
    }

    private static IQueryable<HistoryBucket> CountBuckets(IQueryable<MusicView> views, string period,
        DateTimeOffset start, DateTimeOffset now)
    {
        views = views.Where(view => view.CreateDateTime >= start && view.CreateDateTime <= now);
        var groups = period switch
        {
            "daily" => views.GroupBy(view => new { view.MusicId, Index = EF.Functions.DateDiffHour(start, view.CreateDateTime) }),
            "monthly" => views.GroupBy(view => new { view.MusicId, Index = EF.Functions.DateDiffDay(start, view.CreateDateTime) }),
            _ => views.GroupBy(view => new { view.MusicId, Index = EF.Functions.DateDiffMonth(start, view.CreateDateTime) })
        };
        return groups.Select(group => new HistoryBucket
        {
            MusicId = group.Key.MusicId,
            Index = group.Key.Index,
            Views = group.LongCount()
        });
    }

    private sealed class HistoryBucket
    {
        public int MusicId { get; init; }
        public int? Index { get; init; }
        public long? Views { get; init; }
    }

    private static MusicViewHistoryResponse FillBuckets(List<HistoryBucket> rows, string period,
        DateTimeOffset start, int count, DateTimeOffset now)
    {
        var buckets = new MusicViewBucket[count];
        for (var index = 0; index < count; index++)
        {
            var time = period switch
            {
                "daily" => start.AddHours(index), "monthly" => start.AddDays(index), _ => start.AddMonths(index)
            };
            buckets[index] = new(time, 0);
        }
        long total = 0;
        foreach (var row in rows)
        {
            if (row.Index is not int index || (uint)index >= (uint)count || row.Views is not long views) continue;
            buckets[index] = buckets[index] with { Views = views };
            total += views;
        }
        return new(period, buckets, total, now);
    }

    private static (DateTimeOffset Start, int Count) Window(string period, DateTimeOffset now) => period switch
    {
        "daily" => (new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero).AddHours(-23), 24),
        "monthly" => (new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero).AddDays(-29), 30),
        _ => (new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero).AddMonths(-11), 12)
    };
}
