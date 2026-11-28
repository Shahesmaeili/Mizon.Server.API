using System.Text.Json.Serialization;

namespace Mizon.Server.Logic.Requests.Musics;

public sealed class MusicLikeRequest : IApiRequest
{
    public Guid MusicPublicId { get; set; }
    [JsonRequired]
    public bool Liked { get; set; }
}
