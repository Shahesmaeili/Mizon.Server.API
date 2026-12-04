using Microsoft.EntityFrameworkCore;
using Mizon.Database;
using Mizon.Database.Entities;
using Mizon.Server.Logic.Operations.Musics;

internal static class MusicViewTrendSqlChecks
{
    internal static async Task RunAsync()
    {
        var fixture = "Mizon_TrackViewTrend_Check_" + Guid.NewGuid().ToString("N");
        var connection = $@"Server=(localdb)\MSSQLLocalDB;Database={fixture};Trusted_Connection=True;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<MizonDatabaseContext>().UseSqlServer(connection).Options;
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var token = limit.Token;
        await using var database = new MizonDatabaseContext(options);
        var ownsFixture = false;
        try
        {
            ownsFixture = await database.Database.EnsureCreatedAsync(token);
            Check(ownsFixture, "isolated database was created");
            var artist = new Client { FirstName = "Fixture", LastName = "Listener" };
            var track = new Music { Title = "Fixture track", IsActive = true };
            var otherTrack = new Music { Title = "Second track", IsActive = true };
            var platform = new PlatformVersion { Version = "1", Platform = new() { Title = "Windows" } };
            var near = new MusicView { Client = artist, Music = track, PlatformVersion = platform };
            var far = new MusicView { Client = artist, Music = track, PlatformVersion = platform };
            var future = new MusicView { Client = artist, Music = track, PlatformVersion = platform };
            database.AddRange(near, far, future, new MusicView { Client = artist, Music = otherTrack, PlatformVersion = platform },
                new MusicPlay { Music = track, Client = artist, PlatformVersion = platform, PlaybackPublicId = Guid.CreateVersion7() },
                new MusicComment { Music = track, Client = artist, PlatformVersion = platform, Text = "Fixture" });
            await database.SaveChangesAsync(token);
            var now = DateTimeOffset.UtcNow;
            await database.MusicViews.Where(view => view.Id == far.Id)
                .ExecuteUpdateAsync(update => update.SetProperty(view => view.CreateDateTime, now.AddMonths(-2)), token);
            await database.MusicViews.Where(view => view.Id == future.Id)
                .ExecuteUpdateAsync(update => update.SetProperty(view => view.CreateDateTime, now.AddDays(1)), token);

            var operation = new MusicViewTrendOperation(database);
            foreach (var (period, length, total) in new[] { ("daily", 24, 1L), ("monthly", 30, 1L), ("yearly", 12, 2L) })
            {
                var response = await operation.HandleAsync(new() { Content = new() { MusicPublicId = track.PublicId, Period = period } }, null, token);
                var series = response.Content;
                Check(series is not null && series.Buckets.Length == length && series.Total == total &&
                    series.Plays == 1 && series.Comments == 1 &&
                    series.Buckets.Any(bucket => bucket.Views == 0) && series.Buckets.Sum(bucket => bucket.Views) == total &&
                    series.Buckets[^1].Views == 1, $"{period} is bounded and zero-filled with isolated aggregate counts");
            }
            var absent = await operation.HandleAsync(new() { Content = new() { MusicPublicId = Guid.NewGuid(), Period = "daily" } }, null, token);
            Check(absent.Error is not null && absent.Content is null, "unknown tracks return a business error");
            Console.WriteLine("PASS SQL Server view trend: hourly/daily/monthly grouping, zero buckets, writes, date bounds, and track isolation.");
        }
        finally
        {
            if (ownsFixture) await database.Database.EnsureDeletedAsync();
        }
    }

    private static void Check(bool condition, string behavior)
    {
        if (!condition) throw new InvalidOperationException(behavior);
    }
}
