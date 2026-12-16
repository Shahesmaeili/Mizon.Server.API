using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Mizon.Server.Logic.Operations.Medias;
using Mizon.Database;
using Mizon.Database.Entities;
using Mizon.Server.Logic.Operations.Musics;
using Mizon.Server.Logic.Requests.Musics;

internal static class MusicViewTrendSqlChecks
{
    internal static async Task RunAsync()
    {
        var fixture = "Mizon_TrackViewTrend_Check_" + Guid.NewGuid().ToString("N");
        var connection = $@"Server=(localdb)\MSSQLLocalDB;Database={fixture};Trusted_Connection=True;TrustServerCertificate=True";
        var reads = new ReadCounter();
        var options = new DbContextOptionsBuilder<MizonDatabaseContext>().UseSqlServer(connection).AddInterceptors(reads).Options;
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
            var noViews = new Music { Title = "Track without views", IsActive = true };
            var inactive = new Music { Title = "Inactive track", IsActive = false };
            database.AddRange(noViews, inactive);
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
            var historyOperation = new MusicViewHistoryOperation(database);
            foreach (var (period, length, total) in new[] { ("daily", 24, 1L), ("monthly", 30, 1L), ("yearly", 12, 2L) })
            {
                var before = reads.Commands;
                var history = await historyOperation.HandleAsync(
                    new() { Content = new() { MusicPublicId = track.PublicId, Period = period } }, null, token);
                Check(history.Content is { } historyData && historyData.Total == total && historyData.Buckets.Length == length
                    && historyData.Buckets[^1].Views == 1 && reads.Commands == before + 1,
                    $"{period} view history preserves bounds and reads the aggregate in one SQL command");
            }
            var emptyHistory = await historyOperation.HandleAsync(
                new() { Content = new() { MusicPublicId = noViews.PublicId, Period = "daily" } }, null, token);
            Check(emptyHistory.Content is { Total: 0, Buckets.Length: 24 }, "the left join preserves an existing track with no views");
            foreach (var unavailableTrack in new[] { inactive.PublicId, Guid.NewGuid() })
            {
                var unavailable = await historyOperation.HandleAsync(
                    new() { Content = new() { MusicPublicId = unavailableTrack, Period = "daily" } }, null, token);
                Check(unavailable.Error is not null && unavailable.Content is null, "inactive and missing tracks are still rejected");
            }
            await CheckStemMixAsync(database, track, otherTrack, reads, token);
            await CheckPlaylistInsightsAsync(database, artist, track, otherTrack, reads, token);
            var input = new Mizon.Server.BaseApiRequest<MusicInsightRequest> { Content = new() { MusicPublicId = track.PublicId } };
            var comments = await new MusicCommentInsightsOperation(database).HandleAsync(input, null, token);
            Check(comments.Content is { Total: 1, Replies: 0, Timed: 0 }, "comment aggregates are independent of view dates");
            var listening = await new MusicListeningInsightsOperation(database).HandleAsync(input, null, token);
            Check(listening.Content is { Plays: 1, Listeners: 1, LatestPlayUtc: not null }, "stored plays and distinct listeners are independent of views");
            var pulse = await new MusicPulseInsightsOperation(database).HandleAsync(input, null, token);
            Check(pulse.Content is { SampleCount: 0, AverageBpm: null }, "pulse reports unavailable measurements without inventing BPM");
            input.Content!.MusicPublicId = otherTrack.PublicId;
            var empty = await new MusicListeningInsightsOperation(database).HandleAsync(input, null, token);
            Check(empty.Content is { Plays: 0, Listeners: 0, LatestPlayUtc: null }, "a different track stays empty");
            Console.WriteLine("PASS SQL Server view trend: hourly/daily/monthly grouping, zero buckets, writes, date bounds, and track isolation.");
        }
        finally
        {
            if (ownsFixture) await database.Database.EnsureDeletedAsync();
        }
    }

    private static async Task CheckPlaylistInsightsAsync(MizonDatabaseContext database, Client viewer, Music track,
        Music otherTrack, ReadCounter reads, CancellationToken token)
    {
        var followed = new Client { FirstName = "Followed", LastName = "Owner" };
        var hidden = new Client { FirstName = "Hidden", LastName = "Owner" };
        var status = new ClientFollowStatusType { Id = 203, Title = "Fixture relationship" };
        var now = DateTimeOffset.UtcNow;
        var relationship = new ClientFollow { FollowerClient = viewer, FollowedClient = followed,
            FollowDateTime = now, ClientFollowStatusType = status };
        database.Add(relationship);
        MusicPlaylist Playlist(Client owner, string title, Music music)
        {
            var list = new MusicPlaylist { Client = owner, Title = title, MusicPlaylistMusics = [new() { Music = music }] };
            database.Add(list);
            return list;
        }

        // Insert the newest addition first, so ordering by row ID would fail.
        var newest = Playlist(followed, "Latest addition", track);
        var earlier = Playlist(followed, "Earlier addition", track);
        Playlist(hidden, "Hidden playlist", track);
        Playlist(viewer, "Own playlist", track);
        Playlist(followed, "Different track", otherTrack);
        await database.SaveChangesAsync(token);
        await database.MusicPlaylistMusics.Where(item => item.MusicPlaylistId == newest.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.CreateDateTime, now), token);
        await database.MusicPlaylistMusics.Where(item => item.MusicPlaylistId == earlier.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.CreateDateTime, now.AddMinutes(-1)), token);

        var operation = new MusicPlaylistInsightsOperation(database);
        var input = new Mizon.Server.BaseApiRequest<MusicInsightRequest> { Content = new() { MusicPublicId = track.PublicId } };
        var metadata = new Mizon.Server.RequestMetadata { ClientId = viewer.Id };
        var before = reads.Commands;
        var available = await operation.HandleAsync(input, metadata, token);
        Check(available.Content is { Total: 2, Latest: { } latest } && latest.PublicId == newest.PublicId &&
            reads.Commands == before + 1, "playlist insights count only readable memberships and order additions by timestamp in one read");
        var details = await new MusicPlaylistDetailsOperation(database).HandleAsync(
            new() { Content = new() { MusicPlaylistPublicId = newest.PublicId, PageSize = 10 } }, metadata, token);
        Check(details.Content?.PublicId == newest.PublicId, "latest destination opens with the same access rule");
        relationship.EndDateTime = now;
        await database.SaveChangesAsync(token);
        Check((await operation.HandleAsync(input, metadata, token)).Content is { Total: 0, Latest: null },
            "unfollowing hides the owner in both count and latest");
        Check((await operation.HandleAsync(input, null, token)).Content is null, "playlist insights require a viewer");
        Console.WriteLine("PASS SQL Server: playlist insight privacy, count, timestamp ordering, and navigable destination.");
    }

    private static async Task CheckStemMixAsync(MizonDatabaseContext database, Music track, Music otherTrack,
        ReadCounter reads, CancellationToken token)
    {
        var key = new MediaKey { KeyData = "synthetic" };
        var encryption = new MediaEncryptionType { Id = 203, Title = "Fixture encryption" };
        var storage = new MediaStorageType { Id = 203, Title = "Fixture storage" };
        Media File(string name) => new()
        {
            StoragePath = $"https://fixture.invalid/{name}", EncryptionIV = new byte[16], MediaKey = key,
            MediaEncryptionType = encryption, MediaStorageType = storage, FileName = name,
            FileHash = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"),
            FileSize = 10, ChunkSize = 10, TotalChunks = 1
        };
        var vocals = new MusicFileStemType { Id = 203, Title = "Vocals" };
        var instrumental = new MusicFileStemType { Id = 204, Title = "Instrumental" };
        database.Add(new MusicFile
        {
            Music = track, Media = File("early.flac"), Duration = TimeSpan.FromSeconds(10),
            MusicFileStems = [new() { MusicFileStemType = vocals, Media = File("only-vocals.flac") }]
        });
        await database.SaveChangesAsync(token);
        var voice = File("vocals.flac");
        var music = File("instrumental.flac");
        var complete = new MusicFile
        {
            Music = track, Media = File("complete.flac"), Duration = TimeSpan.FromSeconds(10),
            MusicFileStems =
            [
                new() { MusicFileStemType = vocals, Media = voice },
                new() { MusicFileStemType = instrumental, Media = music }
            ]
        };
        database.Add(complete);
        await database.SaveChangesAsync(token);

        var operation = new MusicStemMixOperation(database);
        var before = reads.Commands;
        var mix = await operation.HandleAsync(new() { Content = new() { MusicPublicId = track.PublicId } }, null, token);
        Check(mix.Content is { IsAvailable: true } result && result.MusicFilePublicId == complete.PublicId &&
            result.VocalsMediaPublicId == voice.PublicId && result.InstrumentalMediaPublicId == music.PublicId &&
            reads.Commands == before + 1, "the first complete stem pair is selected in one SQL command");
        var empty = await operation.HandleAsync(new() { Content = new() { MusicPublicId = otherTrack.PublicId } }, null, token);
        Check(empty.Content is { IsAvailable: false }, "an existing track without files has no available mix");
        var missing = await operation.HandleAsync(new() { Content = new() { MusicPublicId = Guid.NewGuid() } }, null, token);
        Check(missing.Error is not null && missing.Content is null, "an unknown track retains the not-found business error");

        var sourceArtist = new Person { FirstName = "Original", LastName = "Singer" };
        var alternateArtist = new Person { FirstName = "Alternate", LastName = "Singer" };
        var ready = await database.MusicVoiceVariantStatusTypes.SingleAsync(type => type.Title == "Ready", token);
        var processing = await database.MusicVoiceVariantStatusTypes.SingleAsync(type => type.Title == "Processing", token);
        var model = new PersonVoiceModel { Person = alternateArtist, Name = "Alternate voice" };
        var convertedVoice = File("converted-vocals.flac");
        var convertedMix = File("converted-mix.flac");
        database.Add(new MusicContributor { Music = track, Person = sourceArtist, MusicContributorTypeId = 1 });
        database.AddRange(new MusicVoiceVariant
        {
            Music = track, PersonVoiceModelVersion = new() { PersonVoiceModel = model, Version = 1 },
            MusicVoiceVariantStatusType = ready,
            SourceVocalMusicFileStem = complete.MusicFileStems[0],
            SourceInstrumentalMusicFileStem = complete.MusicFileStems[1],
            MusicFile = new()
            {
                Music = track, Media = convertedMix, Duration = complete.Duration, MusicFileStems =
                [
                    new() { MusicFileStemType = vocals, Media = convertedVoice },
                    new() { MusicFileStemType = instrumental, Media = music }
                ]
            }
        },
        new MusicVoiceVariant
        {
            Music = track,
            PersonVoiceModelVersion = new() { PersonVoiceModel = model, Version = 2 },
            MusicVoiceVariantStatusType = processing,
            SourceVocalMusicFileStem = complete.MusicFileStems[0],
            SourceInstrumentalMusicFileStem = complete.MusicFileStems[1]
        },
        new MusicVoiceVariant
        {
            Music = track,
            PersonVoiceModelVersion = new()
            {
                PersonVoiceModel = new() { Person = sourceArtist, Name = "Original voice" },
                Version = 1
            },
            MusicVoiceVariantStatusType = ready,
            SourceVocalMusicFileStem = complete.MusicFileStems[0],
            SourceInstrumentalMusicFileStem = complete.MusicFileStems[1],
            MusicFile = new()
            {
                Music = track, Media = File("original-voice-mix.flac"), Duration = complete.Duration,
                MusicFileStems =
                [
                    new() { MusicFileStemType = vocals, Media = File("original-voice-vocals.flac") },
                    new() { MusicFileStemType = instrumental, Media = music }
                ]
            }
        });
        await database.SaveChangesAsync(token);
        var variants = new MusicVoiceVariantsOperation(database);
        var variantRequest = new Mizon.Server.BaseApiRequest<MusicInsightRequest> { Content = new() { MusicPublicId = track.PublicId } };
        var sound = await variants.HandleAsync(variantRequest, null, token);
        Check(sound.Content?.Items is [var selectable] && selectable.PersonPublicId == alternateArtist.PublicId
            && selectable.MixMediaPublicId == convertedMix.PublicId && selectable.VocalsMediaPublicId == convertedVoice.PublicId
            && selectable.InstrumentalMediaPublicId == music.PublicId,
            "voice choices exclude the original singer and pending jobs, and reuse the canonical instrumental");
        var unchangedMix = await operation.HandleAsync(new() { Content = new() { MusicPublicId = track.PublicId } }, null, token);
        Check(unchangedMix.Content?.MusicFilePublicId == complete.PublicId, "alternate playback preserves canonical stems");

        var media = new MediaOperation(database, new PublicPeerMediaManifestStore(null));
        var metadata = await media.HandleAsync(new() { Content = new() { MediaPublicId = voice.PublicId } }, null, token);
        Check(metadata.Content is { PeerManifestLookupAllowed: false }, "disabled peer publishing is stated by media metadata");
        var enabled = new MediaOperation(database, new PublicPeerMediaManifestStore(Path.GetTempPath()));
        var candidate = await enabled.HandleAsync(new() { Content = new() { MediaPublicId = voice.PublicId } }, null, token);
        Check(candidate.Content is { PeerManifestLookupAllowed: true }, "valid metadata can request the live peer manifest when enabled");
        var video = new MusicVideo { Music = track, Media = File("fixture.mp4"), CoverMedia = File("fixture.jpg"), IsActive = true };
        database.Add(video);
        await database.SaveChangesAsync(token);
        var details = new MusicOperation(database);
        Mizon.Server.BaseApiRequest<MusicRequest> VideoRequest(Music music) => new() { Content = new() { MusicPublicId = music.PublicId } };
        var client = new Mizon.Server.RequestMetadata { ClientId = -1 };
        Check((await details.HandleAsync(VideoRequest(track), client, token)).Content?.MusicVideo is { } linked &&
            linked.PublicId == video.PublicId && linked.MediaPublicId == video.Media!.PublicId &&
            linked.CoverMediaPublicId == video.CoverMedia!.PublicId,
            "track details carry the active video and its own cover");
        Check((await details.HandleAsync(VideoRequest(otherTrack), client, token)).Content is { MusicVideo: null },
            "unrelated tracks never expose the cover");
        video.IsActive = false;
        await database.SaveChangesAsync(token);
        Check((await details.HandleAsync(VideoRequest(track), client, token)).Content is { MusicVideo: null },
            "inactive video and cover stay hidden");
        Console.WriteLine("PASS SQL Server: active music-video linking and associated cover.");
        Console.WriteLine("PASS SQL Server: view history 2 -> 1 command, stem mix 3 -> 1 command, empty tracks and peer hint.");
    }

    private sealed class ReadCounter : DbCommandInterceptor
    {
        internal int Commands { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Commands++;
            return ValueTask.FromResult(result);
        }
    }

    private static void Check(bool condition, string behavior)
    {
        if (!condition) throw new InvalidOperationException(behavior);
    }
}
