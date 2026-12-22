using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Mizon.Database;
using Mizon.Server;
using Mizon.Server.API;
using Mizon.Server.API.Caching;
using Mizon.Server.API.Endpoints;
using Mizon.Server.API.JsonSerializerContexts;
using Mizon.Server.API.Middlewares;
using Mizon.Server.API.Services;
using Mizon.Server.Logic;
using Mizon.Server.Logic.Operations.Clients;
using Mizon.Server.Logic.Operations.Medias;
using Mizon.Server.Logic.Requests.Clients;
using Mizon.Server.Logic.Requests.Musics;

internal static class RequestInputValidationChecks
{
    private const string EmptyId = "00000000-0000-0000-0000-000000000000";

    public static async Task RunAsync()
    {
        var account = Guid.NewGuid();
        var session = Guid.NewGuid();
        var sampleId = Guid.NewGuid();
        var operationResolutions = 0;
        var menuResolutions = 0;
        var otherAccount = Guid.NewGuid();
        var otherSession = Guid.NewGuid();

        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Secret"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            ["Jwt:Issuer"] = "validation-fixture",
            ["Jwt:Audience"] = "validation-fixture",
            [$"WindowsExplorerMenu:Clients:{otherAccount:D}"] = "playlists,unknown,playlists",
        });
        builder.Services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.TypeInfoResolverChain.Insert(0, MizonJsonContexts.Default));
        builder.Services.AddMizonServer();
        builder.Services.AddMizonLogic();
        builder.Services.AddMizonResponseCaching(builder.Configuration);
        builder.Services.AddScoped(provider =>
        {
            Interlocked.Increment(ref menuResolutions);
            return new WindowsExplorerMenuOperation(provider.GetRequiredService<IConfiguration>());
        });
        builder.Services.AddScoped<RequestMetadata>();
        builder.Services.AddSingleton<JwtTokenService>();
        builder.Services.AddSingleton<IClientSessionAuthorization>(new FixtureSessionAuthorization(account, session, otherAccount, otherSession));
        builder.Services.AddSingleton<IClientSessionEvents, FixtureEvents>();
        builder.Services.AddSingleton(new DbContextOptions<MizonDatabaseContext>());
        builder.Services.AddSingleton(new LocalMediaContentStore([]));
        builder.Services.AddSingleton(new PublicPeerMediaManifestStore(null));
        builder.Services.AddScoped<MizonDatabaseContext>(_ =>
        {
            Interlocked.Increment(ref operationResolutions);
            throw new InvalidOperationException("An invalid HTTP request reached operation resolution.");
        });
        builder.Services.AddAuthentication("jwt")
            .AddScheme<AuthenticationSchemeOptions, JwtAuthenticationHandler>("jwt", _ => { });
        builder.Services.AddAuthorization(options =>
            options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        await using var app = builder.Build();
        app.UseMizonRequestLocalization();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseMiddleware<ClientContextMiddleware>();
        app.UseOutputCache();

        ClientEndpoints.Map(app);
        MusicEndpoints.Map(app);
        PersonEndpoints.Map(app);
        MediaEndpoints.Map(app);
        StoryEndpoints.Map(app);
        SearchEndpoints.Map(app);
        await app.StartAsync();

        var uri = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var http = new HttpClient { BaseAddress = new Uri(uri), Timeout = TimeSpan.FromSeconds(10) };
        var token = app.Services.GetRequiredService<JwtTokenService>().GenerateAccessToken(account, session);
        var versions = app.Services.GetRequiredService<ResponseCacheVersions>();
        var domains = Enum.GetValues<ResponseCacheDomain>();
        var snapshot = versions.Capture(domains, clientId: 1);
        ClientContextMiddleware.Clients.TryAdd(account, 1);
        ClientContextMiddleware.Clients.TryAdd(otherAccount, 2);

        try
        {
            var invalid = CreateInvalidCases(sampleId);
            string[] noInput =
            [
                "GET /Clients/Me", "GET /Clients/ClientMoodTypes", "GET /Clients/Sessions",
                "POST /Clients/Logout", "POST /Clients/TerminateOtherSessions",
                "GET /Musics/MusicGenreTypes", "GET /Musics/MusicReactionTypes"
            ];

            VerifyCacheCoverage(app);
            var mapped = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
                .OfType<RouteEndpoint>()
                .SelectMany(endpoint => endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods
                    .Select(method => $"{method} {endpoint.RoutePattern.RawText}"))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var covered = invalid.Select(test => $"{(test.Body is null ? "GET" : "POST")} {test.Path.Split('?', 2)[0]}")
                .Concat(noInput).ToHashSet(StringComparer.OrdinalIgnoreCase);
            Require(mapped.SetEquals(covered),
                $"Every production route is audited. Missing [{string.Join(", ", mapped.Except(covered))}]. Extra [{string.Join(", ", covered.Except(mapped))}].");

            foreach (var test in invalid)
            {
                using var response = await SendAsync(test.Path, test.Body, test.Language);
                Require(response.StatusCode == test.Status, $"{test.Path} returned {(int)response.StatusCode}, expected {(int)test.Status}");
                if (test.Error is int code)
                {
                    using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                    var error = json.RootElement.GetProperty("error");
                    Require(error.GetProperty("code").GetInt32() == code, $"{test.Path} retains error code {code}");
                    if (test.Language == "fa-IR")
                        Require(error.GetProperty("title").GetString()!.Any(c => c is >= '\u0600' and <= '\u06FF'),
                            $"{test.Path} localizes the validation error");
                }
            }

            using var auth = await SendAsync($"/Musics/Music?MusicPublicId={EmptyId}", authenticated: false);
            Require(auth.StatusCode == HttpStatusCode.Unauthorized, "auth precedes feature validation");

            using var shortSearch = await SendAsync("/Search/Global?Query=x");
            Require(shortSearch.StatusCode == HttpStatusCode.OK &&
                shortSearch.Content.Headers.ContentType?.MediaType == "application/x-ndjson" &&
                (await shortSearch.Content.ReadAsStringAsync()).Length == 0, "short search still returns an empty stream");

            Require(operationResolutions == 0, "invalid routes never resolved a database-backed operation");
            Require(versions.IsCurrent(domains, snapshot, clientId: 1), "invalid writes do not invalidate the response cache");
            var jsonOptions = app.Services.GetRequiredService<IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>().Value.SerializerOptions;
            ValidateAcceptedInputs(sampleId, jsonOptions);
            await VerifyCancellationAsync(app.Services);

            Require(menuResolutions == 0, "Invalid Explorer menu input is rejected before resolving its operation.");
            const string menuPath = "/Clients/WindowsExplorerMenu";
            using var unauthorizedMenu = await SendAsync(menuPath, authenticated: false);
            Require(unauthorizedMenu.StatusCode == HttpStatusCode.Unauthorized && menuResolutions == 0,
                "The Explorer menu requires an authenticated session.");

            using var english = await SendAsync(menuPath, language: "en-US");
            using var cached = await SendAsync(menuPath, language: "en-US");
            Require(english.Headers.Contains("Mizon-Cache-Until") && menuResolutions == 1,
                "Explorer menu replies are privately cached.");
            using var englishJson = JsonDocument.Parse(await cached.Content.ReadAsStringAsync());
            var defaults = englishJson.RootElement.GetProperty("content").GetProperty("items");
            Require(defaults.GetArrayLength() == 2 && defaults[0].GetProperty("title").GetString() == "Music"
                && defaults[1].GetProperty("route").GetString() == "mizon://playlists"
                && defaults[1].GetProperty("logo").GetString() == "playlists", "Explorer menu order, route and logo are serialized.");

            using var persian = await SendAsync(menuPath, language: "fa-IR");
            using var persianJson = JsonDocument.Parse(await persian.Content.ReadAsStringAsync());
            Require(menuResolutions == 2 && persianJson.RootElement.GetProperty("content").GetProperty("items")[0]
                .GetProperty("title").GetString() == "موسیقی", "Explorer menu cache varies by app language.");

            var otherToken = app.Services.GetRequiredService<JwtTokenService>().GenerateAccessToken(otherAccount, otherSession);
            using var customized = await SendAsync(menuPath, language: "en-US", accessToken: otherToken);
            using var customizedJson = JsonDocument.Parse(await customized.Content.ReadAsStringAsync());
            var customizedItems = customizedJson.RootElement.GetProperty("content").GetProperty("items");
            Require(menuResolutions == 3 && customizedItems.GetArrayLength() == 1
                && customizedItems[0].GetProperty("key").GetString() == "playlists",
                "Explorer menu order/subset is selected by authenticated account and isolated by cache.");
            using var withBody = new HttpRequestMessage(HttpMethod.Get, menuPath)
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json")
            };
            withBody.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var rejectedBody = await http.SendAsync(withBody);
            Require(rejectedBody.StatusCode == HttpStatusCode.BadRequest && menuResolutions == 3,
                "An unexpected GET body never resolves the Explorer menu operation.");
            Console.WriteLine("PASS Explorer menu: auth, input rejection, localization, account override and cache isolation.");
            Console.WriteLine($"PASS request validation: {mapped.Count} mapped HTTP routes, {invalid.Length} malformed requests, no operation or cache invalidation, auth, localization and cancellation.");
        }
        finally
        {
            ClientContextMiddleware.Clients.TryRemove(account, out _);
            ClientContextMiddleware.Clients.TryRemove(otherAccount, out _);
        }

        async Task<HttpResponseMessage> SendAsync(string path, string? body = null, string? language = null, bool authenticated = true, string? accessToken = null)
        {
            using var request = new HttpRequestMessage(body is null ? HttpMethod.Get : HttpMethod.Post, path);
            if (authenticated) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken ?? token);
            if (language is not null) request.Headers.Add("Accept-Language", language);
            if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            return await http.SendAsync(request);
        }
    }

    private static void VerifyCacheCoverage(IEndpointRouteBuilder routes)
    {
        var liveReads = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "/Search/Global", "/Clients/Sessions", "/Medias/MediaContent", "/Medias/PeerManifest", "/Musics/MusicSuggestion"
        };
        var readPosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "/Clients/FollowingActivities", "/Musics/MusicLibrary", "/Musics/MusicPlaylists",
            "/Musics/MusicPlaylistDetails", "/Musics/MusicFeatures"
        };
        foreach (var route in routes.DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>())
        {
            var path = route.RoutePattern.RawText!;
            var context = new DefaultHttpContext();
            context.SetEndpoint(route);
            foreach (var method in route.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods)
            {
                context.Request.Method = method;
                var cacheable = method == "GET" && !liveReads.Contains(path) || method == "POST" && readPosts.Contains(path);
                Require((ResponseCacheCatalog.GetRule(context) is not null) == cacheable, $"{method} {path} uses its declared cache policy");
            }
        }
    }

    private static InvalidCase[] CreateInvalidCases(Guid id)
    {
        var emptyBody = """{"content":{}}""";
        var onlyMusic = $$$"""{"content":{"musicPublicId":"{{{id}}}"}}""";
        return
        [
            new("/Clients/WindowsExplorerMenu?clientPublicId=override", Status: HttpStatusCode.BadRequest),
            new("/Clients/Login", emptyBody, 1001, Language: "fa-IR"),
            new("/Clients/Login", """{"content":{"username":"fixture","password":"test"}}""", 1000),
            new("/Clients/Login", """{"content":{"emailAddress":"invalid","password":"test"}}""", 1001),
            new("/Clients/Register", """{"content":{"firstName":"Jane","lastName":"Example","username":"valid.user","emailAddress":"jane@example.invalid","password":"short"}}""", 21000),
            new($"/Clients/ClientProfile?ClientPublicId={EmptyId}", Error: 400),
            new("/Clients/ClientMoodPreviews?MediaPublicIds=invalid", Error: 21005),
            new("/Clients/ClientMood", $$$"""{"content":{"clientMoodTypePublicId":"{{{EmptyId}}}"}}""", 21005),
            new("/Clients/FollowingActivities", """{"content":{"scope":"series","pageSize":40}}""", 21004),
            new("/Clients/FollowingActivities", """{"content":{"scope":"music","cursor":"1:all:0:1:1"}}""", 21004),
            new("/Clients/FollowingActivities", """{"content":{"pageSize":41}}""", 21004),
            new("/Clients/TerminateSession", emptyBody, 4600),
            new("/Clients/ConfirmSession", emptyBody, 4600),
            new("/Clients/UpdateSessionInactivity", """{"content":{"inactivityDays":9}}""", 4604),
            new("/Clients/UpdateSessionInactivity", emptyBody, Status: HttpStatusCode.BadRequest),

            new($"/Medias/Media?MediaPublicId={EmptyId}", Error: 30000),
            new($"/Medias/MediaContent?MediaPublicId={EmptyId}", Status: HttpStatusCode.NotFound),
            new($"/Medias/PeerManifest?MediaPublicId={EmptyId}", Status: HttpStatusCode.NotFound),

            new($"/Musics/Music?MusicPublicId={EmptyId}", Error: 10000),
            new("/Musics/Music?MusicPublicId=invalid", Status: HttpStatusCode.BadRequest),
            new($"/Musics/MusicSuggestion?ExcludeMusicPublicId={EmptyId}", Error: 9000),
            new($"/Musics/MusicSuggestion?ExcludeMusicPublicId={id}&ExcludeMusicPublicId={id}", Status: HttpStatusCode.BadRequest),
            new("/Musics/MusicSuggestion?limit=10", Status: HttpStatusCode.BadRequest),
            new($"/Musics/MusicAlbumDetails?AlbumPublicId={EmptyId}&Page=0", Error: 10000),
            new($"/Musics/MusicAlbumDetails?AlbumPublicId={id}&Page=-1", Error: 9000),
            new($"/Musics/MusicAlbumDetails?AlbumPublicId={id}&Page=0&Page=1", Status: HttpStatusCode.BadRequest),
            new($"/Musics/MusicAlbumMusics?MusicPublicId={EmptyId}", Error: 10000),
            new($"/Musics/MusicContributorMusics?MusicPublicId={EmptyId}", Error: 10000),
            new($"/Musics/MusicAlbumMusics?MusicPublicId={id}&MusicPublicId={id}", Status: HttpStatusCode.BadRequest),
            new($"/Musics/MusicContributorMusics?MusicPublicId={id}&limit=80", Status: HttpStatusCode.BadRequest),
            new($"/Musics/MusicContributors?MusicPublicId={EmptyId}", Error: 10000),
            new($"/Musics/MusicFile?MusicPublicId={EmptyId}", Error: 10000),
            new($"/Musics/MusicFileWaveform?MusicFilePublicId={EmptyId}"),
            new($"/Musics/MusicFileStructures?MusicFilePublicId={EmptyId}"),
            new("/Musics/MusicFileStructures", Status: HttpStatusCode.BadRequest),
            new("/Musics/MusicFileStructures?MusicFilePublicId=invalid", Status: HttpStatusCode.BadRequest),
            new($"/Musics/MusicFileStructures?MusicFilePublicId={id}&MusicFilePublicId={id}", Status: HttpStatusCode.BadRequest),
            new($"/Musics/MusicFileStructures?MusicFilePublicId={id}&unused=1", Status: HttpStatusCode.BadRequest),
            new($"/Musics/MusicLyric?MusicPublicId={EmptyId}", Error: 10000),
            new($"/Musics/MusicLyricLine?MusicLyricPublicId={EmptyId}", Error: 10003),
            new("/Musics/MusicLike", onlyMusic, Status: HttpStatusCode.BadRequest),
            new("/Musics/MusicLike", """{"content":{"liked":false}}""", 10000),
            new("/Musics/MusicView", emptyBody, 10000),
            new($"/Musics/MusicViewTrend?MusicPublicId={EmptyId}&Period=daily", Error: 10000),
            new($"/Musics/MusicViewTrend?MusicPublicId={id}&Period=hourly", Error: 9000),
            new($"/Musics/MusicViewTrend?MusicPublicId={id}&Period=daily&Period=yearly", Status: HttpStatusCode.BadRequest),
            new("/Musics/MusicPlaylistInsights", Status: HttpStatusCode.BadRequest),
            new("/Musics/MusicPlaylistInsights?MusicPublicId=invalid", Status: HttpStatusCode.BadRequest),
            new($"/Musics/MusicPlaylistInsights?MusicPublicId={EmptyId}", Error: 10000),
            new($"/Musics/MusicPlaylistInsights?MusicPublicId={id}&MusicPublicId={id}", Status: HttpStatusCode.BadRequest),
            new($"/Musics/MusicPlaylistInsights?MusicPublicId={id}&unused=1", Status: HttpStatusCode.BadRequest),
            new("/Musics/MusicVoiceVariants", Status: HttpStatusCode.BadRequest),
            new("/Musics/MusicVoiceVariants?MusicPublicId=invalid", Status: HttpStatusCode.BadRequest),
            new($"/Musics/MusicVoiceVariants?MusicPublicId={EmptyId}", Error: 10000),
            new($"/Musics/MusicVoiceVariants?MusicPublicId={id}&MusicPublicId={id}", Status: HttpStatusCode.BadRequest),
            new($"/Musics/MusicVoiceVariants?MusicPublicId={id}&unused=1", Status: HttpStatusCode.BadRequest),
            new($"/Musics/MusicViewHistory?MusicPublicId={EmptyId}&Period=daily", Error: 10000),
            new($"/Musics/MusicViewHistory?MusicPublicId={id}&Period=hourly", Error: 9000),
            new($"/Musics/MusicViewHistory?MusicPublicId={id}&Period=daily&Period=yearly", Status: HttpStatusCode.BadRequest),
            new($"/Musics/MusicCommentInsights?MusicPublicId={EmptyId}", Error: 10000),
            new($"/Musics/MusicListeningInsights?MusicPublicId={EmptyId}", Error: 10000),
            new($"/Musics/MusicPulseInsights?MusicPublicId={EmptyId}", Error: 10000),
            new($"/Musics/MusicCommentInsights?MusicPublicId={id}&Period=daily", Status: HttpStatusCode.BadRequest),
            new($"/Musics/MusicListeningInsights?MusicPublicId={id}&MusicPublicId={id}", Status: HttpStatusCode.BadRequest),
            new("/Musics/MusicPulseInsights?MusicPublicId=invalid", Status: HttpStatusCode.BadRequest),
            new($"/Musics/MusicStemMix?MusicPublicId={EmptyId}", Error: 10000),
            new($"/Musics/MusicReactions?MusicPublicId={EmptyId}", Error: 10000),
            new("/Musics/MusicReaction", $$$"""{"content":{"musicPublicId":"{{{id}}}","reacted":false}}""", 10004),
            new("/Musics/MusicPlay", onlyMusic, 10008),
            new("/Musics/MusicFeatures", """{"content":{"limit":13}}""", 9000, Language: "fa-IR"),
            new("/Musics/MusicLibrary", """{"content":{"cursor":"0:-1"}}""", 10007),
            new("/Musics/MusicPlaylists", $$$"""{"content":{"musicPublicId":"{{{EmptyId}}}"}}""", 10000),
            new("/Musics/MusicPlaylistDetails", $$$"""{"content":{"musicPlaylistPublicId":"{{{id}}}","cursor":"xyz"}}""", 10007),
            new("/Musics/MusicPlaylistCreate", $$$"""{"content":{"musicPublicId":"{{{id}}}","title":"   "}}""", 10006),
            new("/Musics/MusicPlaylistMembership", onlyMusic, Status: HttpStatusCode.BadRequest),
            new("/Musics/MusicPlaylistMembership", $$$"""{"content":{"musicPublicId":"{{{id}}}","musicPlaylistPublicIds":["{{{EmptyId}}}"]}}""", 9000),
            new($"/Musics/MusicComments?MusicPublicId={id}&After={id}", Error: 10009, Language: "fa-IR"),
            new("/Musics/MusicCommentCreate", $$$"""{"content":{"musicPublicId":"{{{id}}}","text":"ok","tags":[null]}}""", 10009),
            new("/Musics/MusicCommentCreate", $$$"""{"content":{"musicPublicId":"{{{id}}}","text":"ok","timestamp":"-00:00:01"}}""", 10009),
            new("/Musics/MusicCommentTagSearch?Type=unsupported&Query=hello", Error: 10009),
            new("/Musics/MusicCommentVote", $$$"""{"content":{"musicPublicId":"{{{id}}}","musicCommentPublicId":"{{{id}}}","vote":2}}""", 10009),
            new("/Musics/MusicCommentVote", $$$"""{"content":{"musicPublicId":"{{{id}}}","musicCommentPublicId":"{{{id}}}"}}""", Status: HttpStatusCode.BadRequest),

            new($"/Persons/PersonProfile?PersonPublicId={EmptyId}", Error: 40001),
            new("/Persons/FeaturedPersons?TypeCode=other", Error: 40001),
            new($"/Persons/PersonMusics?PersonPublicId={id}&BeforeMusicPublicId={EmptyId}", Error: 40002),
            new("/Persons/PersonFollow", $$$"""{"content":{"personPublicId":"{{{id}}}"}}""", 40001),

            new($"/Stories/Stories?StoryPublicId={EmptyId}", Error: 11000),
            new($"/Stories/StoryDetails?StoryPublicId={EmptyId}", Error: 11000),
            new($"/Stories/MusicStories?MusicPublicId={EmptyId}", Error: 10000),
            new("/Stories/StoryView", emptyBody, 11000),
            new("/Stories/StoryLike", """{"content":{"liked":false}}""", 11000),
            new("/Stories/StoryCreate", $$$"""{"content":{"contentMediaPublicId":"{{{id}}}","storyContentTypePublicId":"{{{id}}}","widgets":[null]}}""", 11002),
            new($"/Search/Global?Query={new string('x', 257)}", Status: HttpStatusCode.BadRequest)
        ];
    }

    private static void ValidateAcceptedInputs(Guid id, JsonSerializerOptions jsonOptions)
    {
        var device = new RequestMetadata
        {
            PlatformVersion = id,
            OsVersion = new Version(1, 0),
            DeviceIdentifier = "synthetic",
            DeviceModel = "synthetic",
            DeviceName = "synthetic",
            DeviceUsername = "synthetic",
        };
        Require(OperationInputValidation.Validate(new LoginRequest { Username = "fixture", Password = "short" }, device) is null,
            "historical nonempty login passwords remain valid");
        Require(OperationInputValidation.Validate(new LoginRequest { Username = "\ud800", Password = "short" }, device)?.Code == 1001,
            "ill-formed UTF-16 logins are rejected before normalization or database access");
        Require(OperationInputValidation.Validate(new ClientMoodRequest(), null) is null,
            "explicit empty mood content clears a mood");
        Require(OperationInputValidation.Validate(new ClientMoodPreviewsRequest { MediaPublicIds = $"{id},{id}" }, null) is null,
            "valid mood preview batches still accept repeated IDs");

        Require(AcceptJson<MusicPlaylistMembershipRequest>($$$"""{"content":{"musicPublicId":"{{{id}}}","musicPlaylistPublicIds":[]}}""", jsonOptions),
            "an explicit empty selection still clears playlist memberships");
        Require(AcceptJson<MusicCommentVoteRequest>($$$"""{"content":{"musicPublicId":"{{{id}}}","musicCommentPublicId":"{{{id}}}","vote":0}}""", jsonOptions),
            "an explicit zero still removes a vote");
        Require(AcceptJson<MusicLikeRequest>($$$"""{"content":{"musicPublicId":"{{{id}}}","liked":false}}""", jsonOptions),
            "an explicit false still removes a like");
        Require(AcceptJson<UpdateSessionInactivityRequest>("""{"content":{"inactivityDays":0}}""", jsonOptions),
            "an explicit zero still resets inactivity");
    }

    private static bool AcceptJson<TRequest>(string json, JsonSerializerOptions options) where TRequest : IApiRequest
    {
        var info = (JsonTypeInfo<BaseApiRequest<TRequest>>)options.GetTypeInfo(typeof(BaseApiRequest<TRequest>));
        var request = JsonSerializer.Deserialize(json, info);
        return request is not null && OperationInputValidation.Validate(request.Content, null) is null;
    }

    private static async Task VerifyCancellationAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var executor = scope.ServiceProvider.GetRequiredService<IApiOperationExecutor>();
        var cancelled = new CancellationToken(canceled: true);
        try
        {
            await executor.ExecuteAsync<LoginOperation, LoginRequest, Mizon.Server.Logic.Responses.Clients.LoginResponse>(
                new(), null, cancelled);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        throw new InvalidOperationException("The validated executor ignored cancellation.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed record InvalidCase(string Path, string? Body = null, int? Error = null,
        HttpStatusCode Status = HttpStatusCode.OK, string? Language = null);

    private sealed class FixtureSessionAuthorization(Guid account, Guid session, Guid otherAccount, Guid otherSession) : IClientSessionAuthorization
    {
        public Task<bool> ValidateAsync(Guid clientPublicId, Guid sessionPublicId, bool trackActivity, CancellationToken cancellationToken) =>
            Task.FromResult((clientPublicId == account && sessionPublicId == session)
                || (clientPublicId == otherAccount && sessionPublicId == otherSession));
    }

    private sealed class FixtureEvents : IClientSessionEvents
    {
        public bool IsOnline(Guid sessionPublicId) => false;
        public Task ChangedAsync(Guid clientPublicId, IReadOnlyList<Guid> revokedSessionPublicIds) => Task.CompletedTask;
        public Task UnconfirmedAsync(Guid clientPublicId) => Task.CompletedTask;
    }
}
