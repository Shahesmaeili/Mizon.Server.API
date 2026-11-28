using System.Text.Json.Serialization;

namespace Mizon.Server.Logic.Requests.Stories;

public sealed class StoryLikeRequest : IApiRequest
{
    public Guid StoryPublicId { get; set; }
    [JsonRequired]
    public bool Liked { get; set; }
}
