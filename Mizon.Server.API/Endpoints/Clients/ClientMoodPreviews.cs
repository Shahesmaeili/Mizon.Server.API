namespace Mizon.Server.API.Endpoints.Clients;

internal sealed class ClientMoodPreviews : IEndpoint
{
    public void Map(IEndpointRouteBuilder builder) =>
        builder.MapGroup(ApiGroups.Clients).MapGet(nameof(ClientMoodPreviews), Handle);

    private static Task<BaseApiResponse<ClientMoodPreviewsResponse>> Handle(
        [AsParameters] ClientMoodPreviewsRequest request, IApiOperationExecutor executor,
        RequestMetadata metadata, CancellationToken cancellationToken) =>
        executor.ExecuteAsync<ClientMoodPreviewsOperation, ClientMoodPreviewsRequest, ClientMoodPreviewsResponse>(
            new() { Content = request }, metadata, cancellationToken);
}
