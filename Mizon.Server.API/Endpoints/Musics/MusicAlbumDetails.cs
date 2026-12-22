using Microsoft.AspNetCore.Http.HttpResults;

namespace Mizon.Server.API.Endpoints.Musics;

internal sealed class MusicAlbumDetails : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder.MapGroup(ApiGroups.Musics).MapGet(nameof(MusicAlbumDetails), Handle);
    }

    private static async Task<Results<Ok<BaseApiResponse<MusicAlbumDetailsResponse>>, BadRequest>> Handle(
        [AsParameters] MusicAlbumDetailsRequest request, IApiOperationExecutor executor, RequestMetadata metadata,
        HttpContext context, CancellationToken cancellationToken)
    {
        var query = context.Request.Query;
        if (query.Count != 2 || !query.TryGetValue(nameof(request.AlbumPublicId), out var album) || album.Count != 1
            || !query.TryGetValue(nameof(request.Page), out var page) || page.Count != 1)
            return TypedResults.BadRequest();
        return TypedResults.Ok(await executor.ExecuteAsync<MusicAlbumDetailsOperation, MusicAlbumDetailsRequest, MusicAlbumDetailsResponse>(
            new() { Content = request }, metadata, cancellationToken));
    }
}
