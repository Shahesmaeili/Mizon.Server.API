namespace Mizon.Server.Logic.Operations.Musics;

public sealed class MusicFileStructuresOperation(MizonDatabaseContext database)
    : IApiOperation<MusicFileStructuresRequest, MusicFileStructuresResponse>
{
    public async Task<BaseApiResponse<MusicFileStructuresResponse>> HandleAsync(BaseApiRequest<MusicFileStructuresRequest> request,
        RequestMetadata? requestMetadata, CancellationToken cancellationToken)
    {
        var file = await database.MusicFiles.AsNoTracking()
            .Where(item => item.PublicId == request.Content!.MusicFilePublicId)
            .Where(item => item.Music!.IsActive)
            .Select(item => new MusicFileStructuresResponse(item.PublicId, item.MusicFileStructures
                .OrderBy(segment => segment.StartTimeInMilliseconds)
                .Select(segment => new MusicFileStructureResponse(segment.MusicFileStructureType!.PublicId,
                    segment.MusicFileStructureType.Title, segment.MusicFileStructureType.PersianTitle,
                    segment.MusicFileStructureType.AccentColorHex, segment.StartTimeInMilliseconds,
                    segment.EndTimeInMilliseconds))
                .ToArray()))
            .SingleOrDefaultAsync(cancellationToken);

        return file is null
            ? new() { Error = new() { Code = OperationErrorCodes.Musics.MusicFileNotFound } }
            : new() { Content = file };
    }
}
