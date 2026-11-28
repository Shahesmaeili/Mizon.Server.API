using System.Text.Json.Serialization;

namespace Mizon.Server.Logic.Requests.Musics;

public sealed class MusicReactionRequest : IApiRequest
{
    public Guid MusicPublicId { get; set; }
    public Guid MusicReactionTypePublicId { get; set; }
    [JsonRequired]
    public bool Reacted { get; set; }
}
