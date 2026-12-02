namespace Mizon.Server.Logic.Requests.Musics;

public sealed class MusicSuggestionRequest : IApiRequest
{
    public Guid? ExcludeMusicPublicId { get; set; }
}
