namespace Mizon.Server.Logic.Operations.Musics;

public sealed class MusicViewHistoryOperation(MizonDatabaseContext database)
    : IApiOperation<MusicViewTrendRequest, MusicViewHistoryResponse>
{
    public async Task<BaseApiResponse<MusicViewHistoryResponse>> HandleAsync(BaseApiRequest<MusicViewTrendRequest> request,
        RequestMetadata? metadata, CancellationToken token)
    {
        var input = request.Content!;
        var id = await MusicInsightTracks.Active(database, input.MusicPublicId).Select(track => (int?)track.Id).FirstOrDefaultAsync(token);
        if (id is null) return MusicInsightTracks.NotFound<MusicViewHistoryResponse>();

        var history = await MusicViewTrendOperation.ReadHistoryAsync(database, id.Value, input.Period!, DateTimeOffset.UtcNow, token);
        return new() { Content = history };
    }
}

public sealed class MusicCommentInsightsOperation(MizonDatabaseContext database)
    : IApiOperation<MusicInsightRequest, MusicCommentInsightsResponse>
{
    public async Task<BaseApiResponse<MusicCommentInsightsResponse>> HandleAsync(BaseApiRequest<MusicInsightRequest> request,
        RequestMetadata? metadata, CancellationToken token)
    {
        var result = await MusicInsightTracks.Active(database, request.Content!.MusicPublicId)
            .Select(track => new MusicCommentInsightsResponse(
                track.MusicComments.LongCount(),
                track.MusicComments.LongCount(comment => comment.ParentMusicCommentId != null),
                track.MusicComments.LongCount(comment => comment.Timestamp != null)))
            .FirstOrDefaultAsync(token);

        return result is null ? MusicInsightTracks.NotFound<MusicCommentInsightsResponse>() : new() { Content = result };
    }
}

public sealed class MusicListeningInsightsOperation(MizonDatabaseContext database)
    : IApiOperation<MusicInsightRequest, MusicListeningInsightsResponse>
{
    public async Task<BaseApiResponse<MusicListeningInsightsResponse>> HandleAsync(BaseApiRequest<MusicInsightRequest> request,
        RequestMetadata? metadata, CancellationToken token)
    {
        var result = await MusicInsightTracks.Active(database, request.Content!.MusicPublicId)
            .Select(track => new MusicListeningInsightsResponse(
                track.MusicPlays.LongCount(),
                track.MusicPlays.Select(play => play.ClientId).Distinct().LongCount(),
                track.MusicPlays.Max(play => (DateTimeOffset?)play.CreateDateTime)))
            .FirstOrDefaultAsync(token);

        return result is null ? MusicInsightTracks.NotFound<MusicListeningInsightsResponse>() : new() { Content = result };
    }
}

public sealed class MusicPulseInsightsOperation(MizonDatabaseContext database)
    : IApiOperation<MusicInsightRequest, MusicPulseInsightsResponse>
{
    public async Task<BaseApiResponse<MusicPulseInsightsResponse>> HandleAsync(BaseApiRequest<MusicInsightRequest> request,
        RequestMetadata? metadata, CancellationToken token)
    {
        if (!await MusicInsightTracks.Active(database, request.Content!.MusicPublicId).AnyAsync(token))
            return MusicInsightTracks.NotFound<MusicPulseInsightsResponse>();

        // There is no persisted, opt-in pulse data source yet.
        return new() { Content = new(0, null) };
    }
}

internal static class MusicInsightTracks
{
    internal static IQueryable<Music> Active(MizonDatabaseContext database, Guid key) =>
        database.Musics.AsNoTracking().Where(track => track.PublicId == key && track.IsActive);

    internal static BaseApiResponse<TResponse> NotFound<TResponse>() where TResponse : IApiResponse =>
        new() { Error = new() { Code = OperationErrorCodes.Musics.MusicNotFound } };
}
