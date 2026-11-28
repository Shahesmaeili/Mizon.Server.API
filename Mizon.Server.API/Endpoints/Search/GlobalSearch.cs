using Mizon.Server.API.JsonSerializerContexts;
using Mizon.Server.Logic;

namespace Mizon.Server.API.Endpoints.Search;

internal sealed class GlobalSearch : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder.MapGroup(ApiGroups.Search)
            .MapGet("Global", Handle);
    }

    private static Task Handle(
        [AsParameters] GlobalSearchRequest request,
        GlobalSearchOperation operation,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        context.Response.Headers.CacheControl = "no-store";
        if (OperationInputValidation.Validate(request, null) is not null)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return Task.CompletedTask;
        }

        context.Response.ContentType = "application/x-ndjson";
        if (request.Query.AsSpan().Trim().Length < 2) return Task.CompletedTask;

        return NdjsonResponseWriter.WriteAsync(
            operation.SearchAsync(request, cancellationToken),
            context.Response.BodyWriter,
            MizonJsonContexts.Default.GlobalSearchItemResponse,
            cancellationToken);
    }
}
