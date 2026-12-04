namespace Mizon.Server.Logic.Responses.Musics;

public sealed record MusicViewTrendResponse(string Period, MusicViewBucket[] Buckets, long Total, long Plays,
    long Comments, DateTimeOffset AsOfUtc) : IApiResponse;

public sealed record MusicViewBucket(DateTimeOffset StartUtc, long Views);
