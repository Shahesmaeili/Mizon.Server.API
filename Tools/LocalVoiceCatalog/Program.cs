using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Mizon.Database;
using Mizon.Server.Logic.Operations.Musics;

if (args.Length < 4 || args[0] != "--local-development")
{
    Console.Error.WriteLine("""
        LocalVoiceCatalog --local-development artist <name> <latin-name>
        LocalVoiceCatalog --local-development external-model <person-id> <name> <version> <weights> <index-or-dash>
        LocalVoiceCatalog --local-development source <track-id> <audio> <seconds> [<vocals> <instrumental>]
        LocalVoiceCatalog --local-development model <person-id> <name> <version> <weights> <index-or-dash> <vocal-stem-id>...
        LocalVoiceCatalog --local-development variant <track-id> <version-id> <source-file-id> <mix> <vocals> <seconds>
        """);
    return 2;
}

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) => { eventArgs.Cancel = true; cancellation.Cancel(); };
var options = new DbContextOptionsBuilder<MizonDatabaseContext>()
    .UseSqlServer("Server=localhost;Database=Mizon;Trusted_Connection=True;TrustServerCertificate=True").Options;
await using var database = new MizonDatabaseContext(options);
var operations = new MusicVoiceCatalog(database);
var token = cancellation.Token;

if (args[1] == "claim" && args.Length == 5)
{
    var claim = await operations.ClaimVariantAsync(Guid.Parse(args[2]), Guid.Parse(args[3]), Guid.Parse(args[4]), token);
    Console.WriteLine($"{claim.State} {claim.PublicId:D}");
    return 0;
}

var publicId = args[1] switch
{
    "artist" when args.Length == 4 => await operations.RegisterArtistAsync(args[2], args[3], token),
    "external-model" when args.Length == 7 =>
        await operations.RegisterExternalModelAsync(Guid.Parse(args[2]), args[3], int.Parse(args[4], CultureInfo.InvariantCulture),
            args[5], args[6] == "-" ? null : args[6], token),
    "fail" when args.Length == 4 && args[3] == "worker_failed" => await operations.FailVariantAsync(Guid.Parse(args[2]), token),
    "source" when args.Length is 5 or 7 =>
        await operations.AttachSourceAsync(Guid.Parse(args[2]), args[3], ParseDuration(args[4]),
            args.Length == 7 ? args[5] : null, args.Length == 7 ? args[6] : null, token),
    "training-source" when args.Length == 8 =>
        await operations.RegisterTrainingSourceAsync(Guid.Parse(args[2]), args[3], args[4], args[5], args[6],
            ParseDuration(args[7]), token),
    "model" when args.Length >= 8 =>
        await operations.RegisterModelAsync(Guid.Parse(args[2]), args[3], int.Parse(args[4], CultureInfo.InvariantCulture),
            args[5], args[6] == "-" ? null : args[6], args[7..].Select(Guid.Parse).ToArray(), token),
    "variant" when args.Length == 8 =>
        await operations.PublishVariantAsync(Guid.Parse(args[2]), Guid.Parse(args[3]), Guid.Parse(args[4]), args[5], args[6],
            ParseDuration(args[7]), token),
    _ => throw new ArgumentException("The command has an invalid number of arguments.")
};
Console.WriteLine(publicId);
return 0;

static TimeSpan ParseDuration(string value) =>
    TimeSpan.FromSeconds(double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture));
