using Mizon.Server.Logic.Operations.Medias;
using Mizon.Server.Logic.Responses.Medias;

namespace Mizon.Server.Logic.Operations.Clients;

public sealed class ClientMoodPreviewsOperation(MizonDatabaseContext database, LocalMediaContentStore store)
    : IApiOperation<ClientMoodPreviewsRequest, ClientMoodPreviewsResponse>
{
    internal const int MaximumImages = 32;
    private const int MaximumImageBytes = 32 * 1024;

    public async Task<BaseApiResponse<ClientMoodPreviewsResponse>> HandleAsync(
        BaseApiRequest<ClientMoodPreviewsRequest> request, RequestMetadata? requestMetadata, CancellationToken cancellationToken)
    {
        if (requestMetadata?.ClientId is null)
            return new() { Error = new() { Code = OperationErrorCodes.Clients.ClientSessionNotFound } };

        Span<Guid> ids = stackalloc Guid[MaximumImages];
        if (!TryParseIds(request.Content?.MediaPublicIds, ids, out var count))
            return InvalidRequest();
        var publicIds = ids[..count].ToArray();

        var previews = await database.ClientMoodTypes.AsNoTracking()
            .Where(mood => mood.IsActive)
            .Where(mood => mood.PreviewMedia != null)
            .Where(mood => publicIds.Contains(mood.PreviewMedia!.PublicId))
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

    internal static bool TryParseIds(string? query, Span<Guid> ids, out int count)
    {
        count = 0;
        if (query is not { Length: > 0 and <= MaximumImages * 37 }) return false;

        ReadOnlySpan<char> text = query;
        Span<Range> ranges = stackalloc Range[MaximumImages + 1];
        var parts = text.Split(ranges, ',', StringSplitOptions.None);
        if (parts > MaximumImages) return false;
        foreach (var range in ranges[..parts])
        {
            if (!Guid.TryParseExact(text[range], "D", out ids[count]) || ids[count] == Guid.Empty) return false;
            count++;
        }
        return true;
    }

    private static BaseApiResponse<ClientMoodPreviewsResponse> InvalidRequest() =>
        new() { Error = new() { Code = OperationErrorCodes.Clients.InvalidClientMood } };
}
