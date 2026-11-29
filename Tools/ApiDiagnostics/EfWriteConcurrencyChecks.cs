using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Mizon.Database;
using Mizon.Database.Entities;
using Mizon.Server;
using Mizon.Server.Logic.Operations.Clients;
using Mizon.Server.Logic.Operations.Musics;
using Mizon.Server.Logic.Requests.Clients;
using Mizon.Server.Logic.Requests.Musics;
using Mizon.Server.Logic.Responses.Clients;

internal static class EfWriteConcurrencyChecks
{
    private const int UsernameUnavailable = 21001;
    private const int EmailUnavailable = 21002;

    internal static async Task RunAsync()
    {
        var databaseName = "Mizon_EfWrites_Check_" + Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<MizonDatabaseContext>().UseSqlServer(
            $"Server=localhost;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True").Options;
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var token = deadline.Token;
        await using var database = new MizonDatabaseContext(options);
        Require(await database.Database.EnsureCreatedAsync(token), "Expected a new isolated database.");
        try
        {
            var platform = new PlatformVersion
            {
                PublicId = Guid.NewGuid(), Version = "11",
                Platform = new() { PublicId = Guid.NewGuid(), Title = "Synthetic Windows" }
            };
            var track = new Music { PublicId = Guid.NewGuid(), Title = "Synthetic track", IsActive = true };
            database.AddRange(platform, track);
            await database.SaveChangesAsync(token);

            var usernameRace = await Task.WhenAll(
                RegisterAsync(options, platform.PublicId, "FixtureUser", "fixture-one@example.test", token),
                RegisterAsync(options, platform.PublicId, "fixtureuser", "fixture-two@example.test", token));
            RequireSingleRegistration(usernameRace, UsernameUnavailable);

            var emailRace = await Task.WhenAll(
                RegisterAsync(options, platform.PublicId, "AnotherFixture", "fixture-shared@example.test", token),
                RegisterAsync(options, platform.PublicId, "SecondFixture", "FIXTURE-SHARED@example.test", token));
            RequireSingleRegistration(emailRace, EmailUnavailable);

            var ownerId = usernameRace.Single(result => result.Content is not null).Content!.ClientId
                ?? throw new InvalidOperationException("Registration did not return an owner.");
            var otherOwnerId = emailRace.Single(result => result.Content is not null).Content!.ClientId
                ?? throw new InvalidOperationException("Registration did not return another owner.");
            var a = new MusicPlaylist { ClientId = ownerId, Title = "Fixture A" };
            var b = new MusicPlaylist { ClientId = ownerId, Title = "Fixture B" };
            database.AddRange(a, b);
            await database.SaveChangesAsync(token);
            database.ChangeTracker.Clear();

            await using (var transaction = await database.Database.BeginTransactionAsync(token))
            {
                await database.Clients.Where(client => client.Id == ownerId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(client => client.UpdateDateTime,
                        client => client.UpdateDateTime), token);
                var observed = new PlaylistWriteObserver();
                var blockedOptions = new DbContextOptionsBuilder<MizonDatabaseContext>(options)
                    .AddInterceptors(observed).Options;
                using var cancelled = CancellationTokenSource.CreateLinkedTokenSource(token);
                var blocked = SetMembershipAsync(blockedOptions, ownerId, track.PublicId, a.PublicId, cancelled.Token);
                await observed.Started.Task.WaitAsync(token);

                await using var unrelated = new MizonDatabaseContext(options);
                var created = await new MusicPlaylistCreateOperation(unrelated).HandleAsync(
                    new() { Content = new() { Title = "Other owner", MusicPublicId = track.PublicId } },
                    new() { ClientId = otherOwnerId }, token);
                Require(created.Content is not null && !blocked.IsCompleted,
                    "A blocked owner must not prevent an unrelated owner from writing.");

                await cancelled.CancelAsync();
                try
                {
                    await blocked;
                    throw new InvalidOperationException("The waiting playlist write did not observe cancellation.");
                }
                catch (OperationCanceledException) when (cancelled.IsCancellationRequested)
                {
                }
                await transaction.CommitAsync(token);
            }

            var outcomes = await Task.WhenAll(
                SetMembershipAsync(options, ownerId, track.PublicId, a.PublicId, token),
                SetMembershipAsync(options, ownerId, track.PublicId, b.PublicId, token));
            Require(outcomes.All(ok => ok), "Both owner snapshots should commit independently.");
            var selected = await database.MusicPlaylistMusics.AsNoTracking()
                .Where(entry => entry.MusicId == track.Id && entry.MusicPlaylist!.ClientId == ownerId)
                .Select(entry => entry.MusicPlaylist!.PublicId).ToListAsync(token);
            Require(selected.Count == 1 && (selected[0] == a.PublicId || selected[0] == b.PublicId),
                "Concurrent snapshots must leave exactly one complete selection.");
            var current = database.MusicPlaylists.AsNoTracking().Where(playlist => playlist.PublicId == selected[0]);
            var timestamp = await current.Select(playlist => playlist.UpdateDateTime).SingleAsync(token);
            Require(await SetMembershipAsync(options, ownerId, track.PublicId, selected[0], token),
                "Repeating a snapshot should succeed.");
            Require(await current.Select(playlist => playlist.UpdateDateTime).SingleAsync(token) == timestamp,
                "Repeating a snapshot must preserve the library activity timestamp.");
            Console.WriteLine("PASS EF write concurrency: normalized identity races, per-owner writes, cancellation and idempotence.");
        }
        finally
        {
            await database.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

    private static async Task<BaseApiResponse<RegisterResponse>> RegisterAsync(
        DbContextOptions<MizonDatabaseContext> options, Guid platform, string username, string email,
        CancellationToken cancellationToken)
    {
        await using var context = new MizonDatabaseContext(options);
        return await new RegisterOperation(context).HandleAsync(
            new()
            {
                Content = new RegisterRequest
                {
                    FirstName = "Synthetic", LastName = "Tester", Username = username,
                    EmailAddress = email, Password = "Synthetic-only-Registration!"
                }
            },
            new()
            {
                PlatformVersion = platform, OsVersion = new(11, 0), DeviceIdentifier = Guid.NewGuid().ToString("N"),
                DeviceName = "Fixture", DeviceUsername = "Fixture", DeviceModel = "Fixture"
            }, cancellationToken);
    }

    private static void RequireSingleRegistration(BaseApiResponse<RegisterResponse>[] results, int expectedError)
    {
        Require(results.Count(result => result.Content is not null) == 1 &&
                results.Count(result => result.Error?.Code == expectedError) == 1,
            $"Expected one registration and one conflict with code {expectedError}.");
    }

    private static async Task<bool> SetMembershipAsync(DbContextOptions<MizonDatabaseContext> options, int ownerId,
        Guid trackId, Guid playlistId, CancellationToken cancellationToken)
    {
        await using var context = new MizonDatabaseContext(options);
        var response = await new MusicPlaylistMembershipOperation(context).HandleAsync(
            new() { Content = new MusicPlaylistMembershipRequest { MusicPublicId = trackId, MusicPlaylistPublicIds = [playlistId] } },
            new() { ClientId = ownerId }, cancellationToken);
        return response.Content is not null;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class PlaylistWriteObserver : DbCommandInterceptor
    {
        internal TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.CommandSource == CommandSource.ExecuteUpdate)
                Started.TrySetResult();
            return ValueTask.FromResult(result);
        }
    }
}
