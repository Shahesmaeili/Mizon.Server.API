namespace Mizon.Server.Logic.Operations.Musics;

public sealed class MusicStemMixOperation(MizonDatabaseContext database)
    : IApiOperation<MusicStemMixRequest, MusicStemMixResponse>
{
    public async Task<BaseApiResponse<MusicStemMixResponse>> HandleAsync(
        BaseApiRequest<MusicStemMixRequest> request,
        RequestMetadata? requestMetadata,
        CancellationToken cancellationToken)
    {
        var track = await database.Musics.AsNoTracking()
            .Where(item => item.PublicId == request.Content!.MusicPublicId)
            .Select(item => new
            {
                Mix = item.MusicFiles
                    .Where(file => !database.MusicVoiceVariants.Any(variant => variant.MusicFileId == file.Id))
                    .Where(file => file.MusicFileStems.Any(stem => stem.MusicFileStemType!.Title == "Vocals")
                        && file.MusicFileStems.Any(stem => stem.MusicFileStemType!.Title == "Instrumental"))
                    .OrderBy(file => file.Id)
                    .Select(file => new MusicStemMixResponse
                    {
                        IsAvailable = true,
                        MusicFilePublicId = file.PublicId,
                        VocalsMediaPublicId = file.MusicFileStems
                            .Where(stem => stem.MusicFileStemType!.Title == "Vocals").OrderBy(stem => stem.Id)
                            .Select(stem => (Guid?)stem.Media!.PublicId).FirstOrDefault(),
                        InstrumentalMediaPublicId = file.MusicFileStems
                            .Where(stem => stem.MusicFileStemType!.Title == "Instrumental").OrderBy(stem => stem.Id)
                            .Select(stem => (Guid?)stem.Media!.PublicId).FirstOrDefault()
                    })
                    .FirstOrDefault()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (track is null)
            return new() { Error = new() { Code = OperationErrorCodes.Musics.MusicNotFound } };

        return new() { Content = track.Mix is { VocalsMediaPublicId: not null, InstrumentalMediaPublicId: not null } available
            ? available : new() { IsAvailable = false } };
    }
}
