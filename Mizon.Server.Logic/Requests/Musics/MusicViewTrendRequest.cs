namespace Mizon.Server.Logic.Requests.Musics;

public sealed class MusicViewTrendRequest : IApiRequest
{
    public Guid MusicPublicId { get; set; }
    public string? Period { get; set; }
}
