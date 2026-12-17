using System.Diagnostics;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mizon.Database;
using Mizon.Server.API;
using Mizon.Server.API.Hubs;
using Mizon.Server.API.JsonSerializerContexts;
using Mizon.Server.API.Services;
using Mizon.Server.Logic.Operations.Clients;
using Mizon.Server.Logic.Operations.Musics.Recognition;

internal static class MusicRecognitionChecks
{
    private static readonly JsonSerializerOptions WireOptions = new(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = MizonJsonContexts.Default,
    };

    internal static async Task RunAsync(string indexPath, string batchPath, Guid? melodyTrack = null)
    {
        var connection = Environment.GetEnvironmentVariable("MIZON_FINGERPRINT_CONNECTION")
            ?? throw new InvalidOperationException("Set MIZON_FINGERPRINT_CONNECTION for the read-only catalog test.");
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(55));
        var token = limit.Token;
        var account = Guid.NewGuid();
        var session = Guid.NewGuid();
        var auth = new FixtureSessionAuthorization(account, session);
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Secret"] = Convert.ToBase64String(SHA256.HashData("Mizon acoustic recognition fixture"u8)),
            ["Jwt:Issuer"] = "recognition-fixture",
            ["Jwt:Audience"] = "recognition-fixture",
        });
        builder.Services.AddDbContextPool<MizonDatabaseContext>(options => options.UseSqlServer(connection));
        builder.Services.AddSingleton<IClientSessionAuthorization>(auth);
        builder.Services.AddSingleton<JwtTokenService>();
        builder.Services.AddAuthentication("jwt").AddScheme<AuthenticationSchemeOptions, JwtAuthenticationHandler>("jwt", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton(_ => new AcousticIndex(indexPath));
        builder.Services.AddScoped<AcousticRecognitionOperation>();
        builder.Services.AddScoped<MelodyRecognitionOperation>();
        builder.Services.AddSignalR(options => options.AddFilter<ActiveSessionHubFilter>())
            .AddJsonProtocol(options => options.PayloadSerializerOptions.TypeInfoResolverChain.Insert(0, MizonJsonContexts.Default));
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapHub<MizonHub>("/mizonHub");
        await app.StartAsync(token);

        var address = new Uri(app.Urls.Single());
        using var http = new HttpClient { BaseAddress = address };
        using var anonymous = await http.PostAsync("/mizonHub/negotiate?negotiateVersion=1", null, token);
        Require(anonymous.StatusCode == HttpStatusCode.Unauthorized, "anonymous transport rejected");
        var jwt = app.Services.GetRequiredService<JwtTokenService>().GenerateAccessToken(account, session);
        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Authorization", "Bearer " + jwt);
        await socket.ConnectAsync(new UriBuilder(address) { Scheme = "ws", Path = "/mizonHub" }.Uri, token);
        using var reader = new SignalRReader(socket);
        await SendAsync(socket, """{"protocol":"json","version":1}""", token);
        using var handshake = await reader.ReadAsync(token);
        Require(!handshake.RootElement.TryGetProperty("error", out _), "the transport negotiated JSON");

        if (melodyTrack is { } expected)
        {
            await RunMelodyAsync(expected);
            return;
        }

        await BeginAsync(socket, "version", 0, token);
        Require((await reader.ReadItemAsync("version", token)).Status == "unsupported_version", "invalid version");
        await reader.DrainCompletionAsync("version", token);

        await BeginAsync(socket, "invalid", 1, token);
        Require((await reader.ReadItemAsync("invalid", token)).Status == "listening", "initial update arrives before upload");
        await SendBatchAsync(socket, "invalid", new(0, [0], [1]), token);
        Require((await reader.ReadItemAsync("invalid", token)).Status == "invalid_fingerprint", "malformed batch reaches no catalog lookup");
        await reader.DrainCompletionAsync("invalid", token);

        await BeginAsync(socket, "empty", 1, token);
        Require((await reader.ReadItemAsync("empty", token)).Status == "listening", "new stream after rejection");
        await SendAsync(socket, """{"type":3,"invocationId":"upload-empty"}""", token);
        Require((await reader.ReadItemAsync("empty", token)).Status == "no_match", "empty stream has an explicit no-match result");
        await reader.DrainCompletionAsync("empty", token);

        await BeginAsync(socket, "cancel", 1, token);
        Require((await reader.ReadItemAsync("cancel", token)).Status == "listening", "opened stream for cancellation");
        await BeginAsync(socket, "busy", 1, token);
        Require((await reader.ReadItemAsync("busy", token)).Status == "busy", "one active search per connection");
        await reader.DrainCompletionAsync("busy", token);
        await SendAsync(socket, """{"type":5,"invocationId":"cancel"}""", token);
        await reader.DrainCompletionAsync("cancel", token);

        var batches = JsonSerializer.Deserialize(await File.ReadAllTextAsync(batchPath, token),
            RecognitionWireJson.Default.AcousticFingerprintBatchArray)!;
        await MeasureAsync("cold");
        await MeasureAsync("warm");

        auth.Active = false;
        await BeginAsync(socket, "revoked", 1, token);
        await reader.ExpectRevocationAsync("revoked", token);
        Console.WriteLine("PASS denied anonymous connection, rejected version and payload, no match, concurrent guard, cancellation cleanup and revoked authorization.");

        async Task RunMelodyAsync(Guid expected)
        {
            await BeginMelodyAsync("unsupported", 0);
            Require((await reader.ReadItemAsync("unsupported", token)).Status == "unsupported_version", "melody version checked");
            await reader.DrainCompletionAsync("unsupported", token);
            await BeginMelodyAsync("invalidMelody");
            Require((await reader.ReadItemAsync("invalidMelody", token)).Status == "listening", "melody accepts streamed input");
            await SendMelodyBatchAsync("invalidMelody", new(1, [6900]));
            Require((await reader.ReadItemAsync("invalidMelody", token)).Status == "invalid_fingerprint", "melody rejects out-of-order input");
            await reader.DrainCompletionAsync("invalidMelody", token);
            await BeginMelodyAsync("cancelMelody");
            Require((await reader.ReadItemAsync("cancelMelody", token)).Status == "listening", "rejection releases the active slot");
            await BeginAsync(socket, "concurrent", 1, token);
            Require((await reader.ReadItemAsync("concurrent", token)).Status == "busy", "one slot shared by both modes");
            await reader.DrainCompletionAsync("concurrent", token);
            await SendAsync(socket, """{"type":5,"invocationId":"cancelMelody"}""", token);
            await reader.DrainCompletionAsync("cancelMelody", token);

            await BeginMelodyAsync("melody");
            Require((await reader.ReadItemAsync("melody", token)).Status == "listening", "melody can restart after cancellation");
            var lines = await File.ReadAllLinesAsync(batchPath, token);
            int expectedPosition = int.Parse(lines[0], System.Globalization.CultureInfo.InvariantCulture);
            int[] pitches = lines[1].Split(',').Select(value => int.Parse(value, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            int sequence = 0;
            foreach (int[] batch in pitches.Chunk(20))
                await SendMelodyBatchAsync("melody", new(sequence++, batch));

            var preliminary = await reader.ReadItemAsync("melody", token);
            Require(preliminary.Status == "searching", "server publishes while the upload is still open");
            await SendAsync(socket, """{"type":3,"invocationId":"upload-melody"}""", token);
            AcousticRecognitionResult final;
            do { final = await reader.ReadItemAsync("melody", token); }
            while (final.Status == "searching");
            Require(final.Status == "completed" && final.Matches.Length > 0 && final.Matches[0].MusicPublicId == expected,
                "correct recording ranked first by the live hub");
            Require(Math.Abs(final.Matches[0].PositionMilliseconds - expectedPosition) <= 500, "matched position is within 500 ms");
            await reader.DrainCompletionAsync("melody", token);
            await BeginMelodyAsync("silence");
            Require((await reader.ReadItemAsync("silence", token)).Status == "listening", "another stream can open after completion");
            await SendMelodyBatchAsync("silence", new(0, new int[40]));
            await SendAsync(socket, """{"type":3,"invocationId":"upload-silence"}""", token);
            Require((await reader.ReadItemAsync("silence", token)).Status == "no_match", "silence cannot create matches");
            await reader.DrainCompletionAsync("silence", token);
            Console.WriteLine($"PASS melody streaming, validation, shared concurrency, cancellation and ranking: {final.Matches[0].Title} at {final.Matches[0].PositionMilliseconds} ms.");

            Task BeginMelodyAsync(string id, int version = 1) =>
                SendAsync(socket, $$"""{"type":4,"invocationId":"{{id}}","target":"RecognizeMelody","arguments":[{{version}}],"streamIds":["upload-{{id}}"]}""", token);

            Task SendMelodyBatchAsync(string id, MelodyPitchBatch batch)
            {
                var payload = JsonSerializer.Serialize(batch, WireOptions);
                return SendAsync(socket, $$"""{"type":2,"invocationId":"upload-{{id}}","item":{{payload}}}""", token);
            }
        }

        async Task MeasureAsync(string id)
        {
            await BeginAsync(socket, id, 1, token);
            Require((await reader.ReadItemAsync(id, token)).Status == "listening", "previous stream released the connection slot");
            var stopwatch = Stopwatch.StartNew();
            var upload = UploadPacedAsync(id, stopwatch);
            double? first = null;
            AcousticRecognitionResult final;
            while (true)
            {
                var update = await reader.ReadItemAsync(id, token);
                if (update.Status == "searching" && update.Matches.Length != 0 && first is null)
                {
                    Require(!upload.IsCompleted, "first matched snapshot arrived before upstream completed");
                    first = stopwatch.Elapsed.TotalSeconds;
                }
                if (update.Status == "completed")
                {
                    final = update;
                    break;
                }
                Require(update.Status == "searching", "expected a streamed progress snapshot");
            }
            await upload;
            await reader.DrainCompletionAsync(id, token);
            Require(first is not null && final.Matches.Any(match => Math.Abs(match.PositionMilliseconds - 36_117) <= 80),
                "correct match with a timestamp before recording ends");
            Console.WriteLine($"PASS duplex SignalR and EF lookup ({id}): first match {first:F2}s, final snapshot {stopwatch.Elapsed.TotalSeconds:F2}s.");
        }

        async Task UploadPacedAsync(string id, Stopwatch stopwatch)
        {
            foreach (var batch in batches)
            {
                var ready = TimeSpan.FromMilliseconds(batch.Frames[^1] * 20 + 820) - stopwatch.Elapsed;
                if (ready > TimeSpan.Zero)
                    await Task.Delay(ready, token);
                await SendBatchAsync(socket, id, batch, token);
            }
            await SendAsync(socket, $$"""{"type":3,"invocationId":"upload-{{id}}"}""", token);
        }
    }

    private static Task BeginAsync(ClientWebSocket socket, string id, int version, CancellationToken token) =>
        SendAsync(socket, $$"""{"type":4,"invocationId":"{{id}}","target":"RecognizeMusic","arguments":[{{version}}],"streamIds":["upload-{{id}}"]}""", token);

    private static Task SendBatchAsync(ClientWebSocket socket, string id, AcousticFingerprintBatch batch, CancellationToken token)
    {
        var payload = JsonSerializer.Serialize(batch, WireOptions);
        return SendAsync(socket, $$"""{"type":2,"invocationId":"upload-{{id}}","item":{{payload}}}""", token);
    }

    private static Task SendAsync(ClientWebSocket socket, string message, CancellationToken token) =>
        socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(message + "\u001e")), WebSocketMessageType.Text, true, token);

    private static void Require(bool expected, string assertion)
    {
        if (!expected)
            throw new InvalidOperationException("Song recognition check: " + assertion);
    }

    private sealed class SignalRReader(ClientWebSocket socket) : IDisposable
    {
        private readonly byte[] _buffer = new byte[16384];
        private readonly Queue<JsonDocument> _messages = [];

        public async Task<JsonDocument> ReadAsync(CancellationToken token)
        {
            while (_messages.Count == 0)
            {
                using var data = new MemoryStream();
                WebSocketReceiveResult message;
                do
                {
                    message = await socket.ReceiveAsync(_buffer, token);
                    if (message.MessageType == WebSocketMessageType.Close)
                        throw new EndOfStreamException();
                    Require(message.MessageType == WebSocketMessageType.Text, "expected a text frame");
                    data.Write(_buffer, 0, message.Count);
                }
                while (!message.EndOfMessage);

                foreach (var json in Encoding.UTF8.GetString(data.ToArray()).Split('\u001e', StringSplitOptions.RemoveEmptyEntries))
                    _messages.Enqueue(JsonDocument.Parse(json));
            }
            return _messages.Dequeue();
        }

        public async Task<AcousticRecognitionResult> ReadItemAsync(string id, CancellationToken token)
        {
            while (true)
            {
                using var message = await ReadAsync(token);
                var value = message.RootElement;
                if (!value.TryGetProperty("invocationId", out var invocation) || invocation.GetString() != id)
                    continue;
                if (value.GetProperty("type").GetInt32() != 2)
                    throw new InvalidOperationException("Stream completed without expected result: " + value);
                return value.GetProperty("item").Deserialize<AcousticRecognitionResult>(WireOptions)!;
            }
        }

        public async Task DrainCompletionAsync(string id, CancellationToken token)
        {
            while (true)
            {
                using var message = await ReadAsync(token);
                var value = message.RootElement;
                if (!value.TryGetProperty("invocationId", out var invocation) || invocation.GetString() != id ||
                    value.GetProperty("type").GetInt32() != 3)
                    continue;
                Require(!value.TryGetProperty("error", out _), "stream completion error contract");
                return;
            }
        }

        public async Task ExpectRevocationAsync(string id, CancellationToken token)
        {
            try
            {
                while (true)
                {
                    using var message = await ReadAsync(token);
                    var value = message.RootElement;
                    if (!value.TryGetProperty("type", out var type))
                        continue;
                    if (type.GetInt32() == 7)
                        return;
                    if (!value.TryGetProperty("invocationId", out var invocation) || invocation.GetString() != id)
                        continue;
                    Require(type.GetInt32() == 3 && value.TryGetProperty("error", out _), "revoked invocation did not publish results");
                    return;
                }
            }
            catch (Exception error) when (error is EndOfStreamException or WebSocketException) { }
        }

        public void Dispose()
        {
            while (_messages.TryDequeue(out var document))
                document.Dispose();
        }
    }
}

[System.Text.Json.Serialization.JsonSerializable(typeof(AcousticFingerprintBatch[]))]
internal sealed partial class RecognitionWireJson : System.Text.Json.Serialization.JsonSerializerContext;
