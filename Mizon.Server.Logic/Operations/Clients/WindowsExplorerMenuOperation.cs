using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace Mizon.Server.Logic.Operations.Clients;

public sealed class WindowsExplorerMenuOperation(IConfiguration configuration)
    : IApiOperation<WindowsExplorerMenuRequest, WindowsExplorerMenuResponse>
{
    private static readonly Entry[] Catalog =
    [
        new("music", "موسیقی", "Music", "mizon://music", "music"),
        new("playlists", "پلی‌لیست‌ها", "Playlists", "mizon://playlists", "playlists")
    ];

    public Task<BaseApiResponse<WindowsExplorerMenuResponse>> HandleAsync(BaseApiRequest<WindowsExplorerMenuRequest> request,
        RequestMetadata? metadata, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (metadata?.ClientPublicId is not Guid clientId || clientId == Guid.Empty)
            return Task.FromResult<BaseApiResponse<WindowsExplorerMenuResponse>>(new()
            {
                Error = new() { Code = OperationErrorCodes.Clients.ClientSessionNotFound }
            });

        bool persian = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fa";
        string? configuredOrder = configuration[$"WindowsExplorerMenu:Clients:{clientId:D}"];
        return Task.FromResult<BaseApiResponse<WindowsExplorerMenuResponse>>(new()
        {
            Content = new() { Items = SelectEntries(configuredOrder, persian) }
        });
    }

    private static WindowsExplorerMenuItem[] SelectEntries(string? configuredOrder, bool persian)
    {
        if (configuredOrder is null)
            return [.. Catalog.Select(entry => entry.Localize(persian))];

        // Configuration is optional and static for now. Unknown keys are ignored.
        var items = new List<WindowsExplorerMenuItem>(Catalog.Length);
        foreach (var key in configuredOrder.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var entry = Array.Find(Catalog, item => item.Key == key);
            if (entry is not null && !items.Exists(item => item.Key == key))
                items.Add(entry.Localize(persian));
        }
        return [.. items];
    }

    private sealed record Entry(string Key, string PersianTitle, string EnglishTitle, string Route, string Logo)
    {
        public WindowsExplorerMenuItem Localize(bool persian) => new(Key, persian ? PersianTitle : EnglishTitle, Route, Logo);
    }
}
