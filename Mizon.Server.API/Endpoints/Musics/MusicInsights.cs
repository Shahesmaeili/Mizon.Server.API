using Microsoft.AspNetCore.Http.HttpResults;

namespace Mizon.Server.API.Endpoints.Musics;

internal sealed class MusicInsights : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(ApiGroups.Musics).RequireAuthorization();
        group.MapGet("MusicViewHistory", Views);
        group.MapGet("MusicCommentInsights", TrackSummary<MusicCommentInsightsOperation, MusicCommentInsightsResponse>);
        group.MapGet("MusicListeningInsights", TrackSummary<MusicListeningInsightsOperation, MusicListeningInsightsResponse>);
        group.MapGet("MusicPlaylistInsights", TrackSummary<MusicPlaylistInsightsOperation, MusicPlaylistInsightsResponse>);
        group.MapGet("MusicVoiceVariants", TrackSummary<MusicVoiceVariantsOperation, MusicVoiceVariantsResponse>);
        group.MapGet("MusicPulseInsights", TrackSummary<MusicPulseInsightsOperation, MusicPulseInsightsResponse>);
    }

    private static async Task<Results<Ok<BaseApiResponse<MusicViewHistoryResponse>>, BadRequest>> Views(
        [AsParameters] MusicViewTrendRequest request, IApiOperationExecutor executor, RequestMetadata metadata,
        HttpContext context, CancellationToken token)
    {
        var query = context.Request.Query;
        if (query.Count != 2 || !HasValue(query, nameof(request.MusicPublicId)) || !HasValue(query, nameof(request.Period)))
            return TypedResults.BadRequest();

        return TypedResults.Ok(await executor.ExecuteAsync<MusicViewHistoryOperation, MusicViewTrendRequest, MusicViewHistoryResponse>(
            new() { Content = request }, metadata, token));
    }

    private static async Task<Results<Ok<BaseApiResponse<TResponse>>, BadRequest>> TrackSummary<TOperation, TResponse>(
        [AsParameters] MusicInsightRequest request, IApiOperationExecutor executor, RequestMetadata metadata,
        HttpContext context, CancellationToken token)
        where TOperation : class, IApiOperation<MusicInsightRequest, TResponse>
        where TResponse : IApiResponse
    {
        var query = context.Request.Query;
        if (query.Count != 1 || !HasValue(query, nameof(request.MusicPublicId))) return TypedResults.BadRequest();

        return TypedResults.Ok(await executor.ExecuteAsync<TOperation, MusicInsightRequest, TResponse>(
            new() { Content = request }, metadata, token));
    }

    private static bool HasValue(IQueryCollection query, string name) =>
        query.TryGetValue(name, out var value) && value.Count == 1 && !string.IsNullOrWhiteSpace(value[0]);
}
