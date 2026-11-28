using System.Text.Json.Serialization;

namespace Mizon.Server.Logic.Requests.Musics;

public sealed class MusicPlaylistMembershipRequest : IApiRequest
{
    public Guid MusicPublicId { get; set; }
    [JsonRequired]
    public List<Guid> MusicPlaylistPublicIds { get; set; } = [];
}
