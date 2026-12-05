namespace Mizon.Server.Logic.Responses.Musics;

public sealed record MusicViewHistoryResponse(string Period, MusicViewBucket[] Buckets, long Total,
    DateTimeOffset AsOfUtc) : IApiResponse;

public sealed record MusicCommentInsightsResponse(long Total, long Replies, long Timed) : IApiResponse;

public sealed record MusicListeningInsightsResponse(long Plays, long Listeners, DateTimeOffset? LatestPlayUtc) : IApiResponse;

public sealed record MusicPulseInsightsResponse(long SampleCount, decimal? AverageBpm) : IApiResponse;
