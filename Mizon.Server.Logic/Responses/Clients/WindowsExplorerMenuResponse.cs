namespace Mizon.Server.Logic.Responses.Clients;

public sealed record WindowsExplorerMenuItem(string Key, string Title, string Route, string Logo);

public sealed class WindowsExplorerMenuResponse : IApiResponse
{
    public WindowsExplorerMenuItem[] Items { get; init; } = [];
}
