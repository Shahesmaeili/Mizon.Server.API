using Microsoft.AspNetCore.Http.HttpResults;

namespace Mizon.Server.API.Endpoints.Musics;

internal sealed class MusicFileStructures : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGroup(ApiGroups.Musics).MapGet(nameof(MusicFileStructures), Handle).RequireAuthorization();

    private static async Task<Results<Ok<BaseApiResponse<MusicFileStructuresResponse>>, BadRequest>> Handle(
        [AsParameters] MusicFileStructuresRequest request, IApiOperationExecutor executor,
        RequestMetadata metadata, HttpContext context, CancellationToken cancellationToken)
    {
        var query = context.Request.Query;
        if (query.Count != 1 || !query.TryGetValue(nameof(MusicFileStructuresRequest.MusicFilePublicId), out var values) ||
            values.Count != 1 || string.IsNullOrWhiteSpace(values[0]))
            return TypedResults.BadRequest();

        return TypedResults.Ok(await executor.ExecuteAsync<MusicFileStructuresOperation, MusicFileStructuresRequest, MusicFileStructuresResponse>(
            new() { Content = request }, metadata, cancellationToken));
    }
}
