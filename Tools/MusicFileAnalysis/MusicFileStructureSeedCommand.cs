using Microsoft.EntityFrameworkCore;
using Mizon.Database;
using Mizon.Server.Logic.Operations.Musics;

internal static class MusicFileStructureSeedCommand
{
    internal static async Task<int> RunAsync(string[] arguments, string connectionString)
    {
        var apply = arguments.Length == 2 && arguments[1] == "--apply";
        if (!apply && arguments.Length != 1)
        {
            Console.Error.WriteLine("Usage: MusicFileAnalysis <--seed-arezoomeh-structure|--seed-safar-structure> [--apply]");
            return 2;
        }

        using var stopping = new CancellationTokenSource();
        ConsoleCancelEventHandler handler = (_, e) => { e.Cancel = true; stopping.Cancel(); };
        Console.CancelKeyPress += handler;
        try
        {
            var options = new DbContextOptionsBuilder<MizonDatabaseContext>().UseSqlServer(connectionString).Options;
            await using var database = new MizonDatabaseContext(options);
            var seed = new MusicFileStructureSeedOperation(database);
            var isSafar = arguments[0] == "--seed-safar-structure";
            var (filePublicId, stored, missing) = isSafar
                ? await seed.SeedSafarAsync(apply, stopping.Token)
                : await seed.SeedArezoomehAsync(apply, stopping.Token);
            var countLabel = apply ? "inserted" : "missing";
            Console.WriteLine($"{(isSafar ? "Safar" : "Arezoomeh")} music file {filePublicId:D}: {stored} stored, {missing} {countLabel}.");
            return 0;
        }
        finally
        {
            Console.CancelKeyPress -= handler;
        }
    }
}
