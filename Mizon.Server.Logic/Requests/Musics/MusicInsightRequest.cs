namespace Mizon.Server.Logic.Requests.Musics;

public sealed class MusicInsightRequest : IApiRequest
{
    public Guid MusicPublicId { get; set; }
}
