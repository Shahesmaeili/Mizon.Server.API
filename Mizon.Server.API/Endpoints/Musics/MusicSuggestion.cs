using Microsoft.AspNetCore.Http.HttpResults;

namespace Mizon.Server.API.Endpoints.Musics;

internal sealed class MusicSuggestion : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGroup(ApiGroups.Musics).MapGet(nameof(MusicSuggestion), Handle).RequireAuthorization();

    private static async Task<Results<Ok<BaseApiResponse<MusicSuggestionResponse>>, BadRequest>> Handle([AsParameters] MusicSuggestionRequest request,
        IApiOperationExecutor executor, RequestMetadata metadata, HttpContext context, CancellationToken token)
    {
        context.Response.Headers.CacheControl = "private, no-store";
        if (context.Request.Query.Count > 1 || context.Request.Query.Any(parameter =>
            !string.Equals(parameter.Key, nameof(MusicSuggestionRequest.ExcludeMusicPublicId), StringComparison.OrdinalIgnoreCase)
            || parameter.Value.Count != 1 || string.IsNullOrWhiteSpace(parameter.Value[0])))
            return TypedResults.BadRequest();

        var response = await executor.ExecuteAsync<MusicSuggestionOperation, MusicSuggestionRequest, MusicSuggestionResponse>(
            new() { Content = request }, metadata, token);
        return TypedResults.Ok(response);
    }
}
