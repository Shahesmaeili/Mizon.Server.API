using Microsoft.AspNetCore.Http.HttpResults;

namespace Mizon.Server.API.Endpoints.Musics;

internal sealed class MusicViewTrend : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGroup(ApiGroups.Musics).MapGet(nameof(MusicViewTrend), Handle).RequireAuthorization();

    private static async Task<Results<Ok<BaseApiResponse<MusicViewTrendResponse>>, BadRequest>> Handle(
        [AsParameters] MusicViewTrendRequest request, IApiOperationExecutor executor, RequestMetadata metadata,
        HttpContext context, CancellationToken token)
    {
        if (context.Request.Query.Count != 2 || context.Request.Query.Any(parameter =>
                parameter.Value.Count != 1 || string.IsNullOrWhiteSpace(parameter.Value[0]) ||
                !string.Equals(parameter.Key, nameof(MusicViewTrendRequest.Period), StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(parameter.Key, nameof(MusicViewTrendRequest.MusicPublicId), StringComparison.OrdinalIgnoreCase)))
            return TypedResults.BadRequest();

        return TypedResults.Ok(await executor.ExecuteAsync<MusicViewTrendOperation, MusicViewTrendRequest, MusicViewTrendResponse>(
            new() { Content = request }, metadata, token));
    }
}
