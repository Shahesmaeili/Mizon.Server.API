using System.Text.Json.Serialization;

namespace Mizon.Server.Logic.Requests.Musics;

public sealed class MusicCommentVoteRequest : IApiRequest
{
    public Guid MusicPublicId { get; set; }
    public Guid MusicCommentPublicId { get; set; }
    [JsonRequired]
    public int Vote { get; set; }
}
