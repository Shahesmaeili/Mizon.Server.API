namespace Mizon.Server.Logic.Requests.Clients;

public sealed class ClientMoodPreviewsRequest : IApiRequest
{
    public string? MediaPublicIds { get; set; }
}
