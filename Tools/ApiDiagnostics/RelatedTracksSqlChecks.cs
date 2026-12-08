using Microsoft.EntityFrameworkCore;
using Mizon.Database;
using Mizon.Database.Entities;
using Mizon.Server.Logic.Operations.Musics;

internal static class RelatedTracksSqlChecks
{
    internal static async Task RunAsync()
    {
        var fixture = "Mizon_RelatedTracks_Check_" + Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<MizonDatabaseContext>()
            .UseSqlServer($@"Server=(localdb)\MSSQLLocalDB;Database={fixture};Trusted_Connection=True;TrustServerCertificate=True").Options;
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var token = timeout.Token;
        await using var database = new MizonDatabaseContext(options);
        var ownsFixture = false;
        try
        {
            ownsFixture = await database.Database.EnsureCreatedAsync(token);
            Check(ownsFixture, "isolated fixture was created");
            var album = new MusicAlbum { Title = "Fixture album" };
            var performer = new Person { FirstName = "Fixture", LastName = "Singer" };
            var composer = new Person { FirstName = "Fixture", LastName = "Composer" };
            var anchor = new Music { Title = "Anchor", MusicAlbum = album, IsActive = true };
            var albumTrack = new Music { Title = "Album track", MusicAlbum = album, IsActive = true };
            var vocalistTrack = new Music { Title = "Vocal collaboration", IsActive = true };
            var composerOnly = new Music { Title = "Composer only", IsActive = true };
            var hidden = new Music { Title = "Hidden", MusicAlbum = album };
            var nonVocal = await database.Set<MusicContributorType>().Where(type => type.Title == "Composer")
                .Select(type => type.Id).SingleAsync(token);
            database.AddRange(
                new MusicContributor { Music = anchor, Person = performer, MusicContributorTypeId = 1 },
                new MusicContributor { Music = anchor, Person = composer, MusicContributorTypeId = nonVocal },
                new MusicContributor { Music = albumTrack, Person = performer, MusicContributorTypeId = 1 },
                new MusicContributor { Music = albumTrack, Person = performer, MusicContributorTypeId = 2 },
                new MusicContributor { Music = vocalistTrack, Person = performer, MusicContributorTypeId = 2 },
                new MusicContributor { Music = composerOnly, Person = performer, MusicContributorTypeId = nonVocal },
                new MusicContributor { Music = composerOnly, Person = composer, MusicContributorTypeId = 1 },
                new MusicContributor { Music = hidden, Person = performer, MusicContributorTypeId = 1 });
            await database.SaveChangesAsync(token);

            var albums = new MusicAlbumMusicsOperation(database);
            var artists = new MusicContributorMusicsOperation(database);
            var albumResult = await albums.HandleAsync(new() { Content = new() { MusicPublicId = anchor.PublicId } }, null, token);
            Check(albumResult.Content!.Musics.Select(track => track.PublicId).SequenceEqual([albumTrack.PublicId]),
                "album contains only active members besides the current song");
            var artistResult = await artists.HandleAsync(new() { Content = new() { MusicPublicId = anchor.PublicId } }, null, token);
            var songs = artistResult.Content!.Musics;
            Check(songs.Count == 2 && songs.Select(track => track.PublicId).ToHashSet().SetEquals([albumTrack.PublicId, vocalistTrack.PublicId]),
                "artist rail matches lead and guest singers, excludes technical-only credits and de-duplicates songs");
            Check(songs.All(track => track.Contributors.Any(credit => credit.PersonPublicId == performer.PublicId && credit.IsVocal == true))
                && songs.All(track => track.DurationSeconds is null && track.GenreTitle is null),
                "discovery credits carry public performer IDs and missing metadata stays missing");
            var releases = Enumerable.Range(1, 13).Select(day => new Music
            {
                Title = $"Release {day}", IsActive = true, ReleaseDateTime = new DateTimeOffset(2020, 1, day, 0, 0, 0, TimeSpan.Zero)
            }).ToArray();
            database.AddRange(releases.Reverse().Select(track => new MusicContributor
            {
                Music = track, Person = performer, MusicContributorTypeId = 1
            }));
            albumTrack.ReleaseDateTime = new DateTimeOffset(2019, 1, 1, 0, 0, 0, TimeSpan.Zero);
            vocalistTrack.ReleaseDateTime = albumTrack.ReleaseDateTime;
            await database.SaveChangesAsync(token);
            var newest = await artists.HandleAsync(new() { Content = new() { MusicPublicId = anchor.PublicId } }, null, token);
            Check(newest.Content!.Musics.Select(track => track.PublicId).SequenceEqual(releases.Reverse().Take(10).Select(track => track.PublicId)),
                "artist rail returns only the ten newest releases in release order, independent of inserted ID order");

            var absent = await albums.HandleAsync(new() { Content = new() { MusicPublicId = hidden.PublicId } }, null, token);
            Check(absent.Error is not null && absent.Content is null, "inactive anchors are unavailable");
            var withoutAlbum = await albums.HandleAsync(new() { Content = new() { MusicPublicId = vocalistTrack.PublicId } }, null, token);
            Check(withoutAlbum.Content is { Musics.Count: 0 }, "an active track without an album returns an empty rail");
            Console.WriteLine("PASS SQL Server related tracks: album exclusion, ten latest releases, vocal roles, deduplication, inactive tracks and discovery metadata.");
        }
        finally
        {
            if (ownsFixture) await database.Database.EnsureDeletedAsync();
        }
    }

    private static void Check(bool success, string scenario)
    {
        if (!success) throw new InvalidOperationException(scenario);
    }
}
