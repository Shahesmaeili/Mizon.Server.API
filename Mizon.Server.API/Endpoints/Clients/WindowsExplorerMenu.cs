using Microsoft.AspNetCore.Http.Features;

namespace Mizon.Server.API.Endpoints.Clients;

internal sealed class WindowsExplorerMenu : IEndpoint
{
    public void Map(IEndpointRouteBuilder builder) =>
        builder.MapGroup(ApiGroups.Clients).MapGet(nameof(WindowsExplorerMenu), Handle).RequireAuthorization();

    private static async Task<IResult> Handle(HttpContext context, IApiOperationExecutor executor,
        RequestMetadata metadata, CancellationToken token)
    {
        // Identity comes from authentication. This route accepts no query arguments or body.
        if (context.Request.Query.Count != 0 ||
            context.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true)
            return Results.BadRequest();

        var response = await executor.ExecuteAsync<WindowsExplorerMenuOperation, WindowsExplorerMenuRequest, WindowsExplorerMenuResponse>(
            new() { Content = new() }, metadata, token);
        return Results.Ok(response);
    }
}
