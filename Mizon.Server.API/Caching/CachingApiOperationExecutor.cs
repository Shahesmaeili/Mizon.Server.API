using Mizon.Server;
using Mizon.Server.Logic.Responses.Medias;
using Mizon.Server.Logic;

namespace Mizon.Server.API.Caching;

public sealed class CachingApiOperationExecutor(ApiOperationExecutor inner, IHttpContextAccessor accessor, ResponseCacheVersions versions) : IApiOperationExecutor
{
    public async Task<BaseApiResponse<TResponse>> ExecuteAsync<TOperation, TRequest, TResponse>(
        BaseApiRequest<TRequest> request, RequestMetadata? metadata, CancellationToken cancellationToken)
        where TOperation : class, IApiOperation<TRequest, TResponse>
        where TRequest : IApiRequest
        where TResponse : IApiResponse
    {
        // This HTTP executor validates even when output caching is disabled.
        cancellationToken.ThrowIfCancellationRequested();
        if (OperationInputValidation.Validate(request.Content, metadata) is { } validationError)
        {
            OperationErrorLocalization.Apply(validationError);
            return new() { Error = validationError };
        }

        var invalidations = ResponseCacheCatalog.GetInvalidatedDomains(typeof(TOperation));
        try
        {
            var response = await inner.ExecuteAsync<TOperation, TRequest, TResponse>(request, metadata, cancellationToken);
            if (response.Error is { } error) OperationErrorLocalization.Apply(error);
            if (accessor.HttpContext is { } http && http.Features.Get<ResponseCacheRequestState>()?.Rule.OperationType == typeof(TOperation))
            {
                var path = response.Content switch
                {
                    MediaResponse media => media.StoragePath,
                    MusicFileResponse file => file.StoragePath,
                    _ => null
                };
                // Presigned links have independent expiration. Without explicit
                // expiry metadata it is safer to bypass their response cache.
                var temporaryUrl = Uri.TryCreate(path, UriKind.Absolute, out var uri)
                    && (uri.Scheme == "https" || uri.Scheme == "http") && uri.Query.Length != 0;
                ResponseCacheOutcome.Set(http, response.IsSuccess && response.Content is not null, response.CacheExpiresAt, temporaryUrl);
            }
            return response;
        }
        finally
        {
            // Also cover a write committed before a subsequent read/serialization
            // error after the input has passed validation.
            if (invalidations is { Length: > 0 }) await versions.InvalidateAsync(metadata?.ClientId ?? 0, invalidations);
        }
    }
}
