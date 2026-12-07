using Microsoft.AspNetCore.Http.HttpResults;

namespace Mizon.Server.API.Endpoints.Musics;

internal sealed class MusicContributorMusics : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder.MapGroup(ApiGroups.Musics).MapGet(nameof(MusicContributorMusics), Handle);
    }

    private static async Task<Results<Ok<BaseApiResponse<MusicTabMusicsResponse>>, BadRequest>> Handle(
        [AsParameters] MusicContributorMusicsRequest request, IApiOperationExecutor executor, RequestMetadata metadata,
        HttpContext context, CancellationToken cancellationToken)
    {
        var query = context.Request.Query;
        if (query.Count != 1 || !query.TryGetValue(nameof(request.MusicPublicId), out var values) || values.Count != 1)
            return TypedResults.BadRequest();
        return TypedResults.Ok(await executor.ExecuteAsync<MusicContributorMusicsOperation, MusicContributorMusicsRequest, MusicTabMusicsResponse>(
            new() { Content = request }, metadata, cancellationToken));
    }
}
