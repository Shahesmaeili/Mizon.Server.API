namespace Mizon.Server.Logic.Requests.Musics;

public sealed class MusicFileStructuresRequest : IApiRequest
{
    public Guid MusicFilePublicId { get; init; }
}
