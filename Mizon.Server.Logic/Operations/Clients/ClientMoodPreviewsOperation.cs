using Mizon.Server.Logic.Operations.Medias;
using Mizon.Server.Logic.Responses.Medias;

namespace Mizon.Server.Logic.Operations.Clients;

public sealed class ClientMoodPreviewsOperation(MizonDatabaseContext database, LocalMediaContentStore store)
    : IApiOperation<ClientMoodPreviewsRequest, ClientMoodPreviewsResponse>
{
    private const int MaximumImages = 32;
    private const int MaximumImageBytes = 32 * 1024;

    public async Task<BaseApiResponse<ClientMoodPreviewsResponse>> HandleAsync(
        BaseApiRequest<ClientMoodPreviewsRequest> request, RequestMetadata? requestMetadata, CancellationToken cancellationToken)
    {
        if (requestMetadata?.ClientId is null)
            return new() { Error = new() { Code = OperationErrorCodes.Clients.ClientSessionNotFound } };

        if (request.Content?.MediaPublicIds is not { Length: > 0 and <= MaximumImages * 37 } query)
            return InvalidRequest();
        var parts = query.Split(',');
        if (parts.Length > MaximumImages) return InvalidRequest();
        var ids = new HashSet<Guid>();
        foreach (var part in parts)
        {
            if (!Guid.TryParseExact(part, "D", out var id) || id == Guid.Empty) return InvalidRequest();
            ids.Add(id);
        }

        var previews = await database.ClientMoodTypes.AsNoTracking()
            .Where(mood => mood.IsActive)
            .Where(mood => mood.PreviewMedia != null)
            .Where(mood => ids.Contains(mood.PreviewMedia!.PublicId))
            .Where(mood => mood.PreviewMedia!.FileSize > 0)
            .Where(mood => mood.PreviewMedia!.FileSize <= MaximumImageBytes)
            .Select(mood => new MediaResponse
            {
                MediaPublicId = mood.PreviewMedia!.PublicId,
                StoragePath = mood.PreviewMedia.StoragePath,
                FileSize = mood.PreviewMedia.FileSize
            })
            .ToListAsync(cancellationToken);
        var result = new ClientMoodPreviewsResponse();
        foreach (var preview in previews)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (result.Images.ContainsKey(preview.MediaPublicId) || store.TryOpen(preview) is not { } content) continue;
            await using var stream = content.Stream;
            if (content.ContentType is not ("image/png" or "image/jpeg" or "image/webp")) continue;
            var bytes = new byte[(int)preview.FileSize];
            await stream.ReadExactlyAsync(bytes, cancellationToken);
            result.Images.Add(preview.MediaPublicId, bytes);
        }

        return new() { Content = result };
    }

    private static BaseApiResponse<ClientMoodPreviewsResponse> InvalidRequest() =>
        new() { Error = new() { Code = OperationErrorCodes.Clients.InvalidClientMood } };
}
