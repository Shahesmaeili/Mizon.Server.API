using Microsoft.EntityFrameworkCore;
using Mizon.Database;
using Mizon.Server.Logic.Operations.Musics;

internal static class ArezoomehStructureSeedCommand
{
    internal static async Task<int> RunAsync(string[] arguments, string connectionString)
    {
        var apply = arguments is ["--seed-arezoomeh-structure", "--apply"];
        if (!apply && arguments is not ["--seed-arezoomeh-structure"])
        {
            Console.Error.WriteLine("Usage: MusicFileAnalysis --seed-arezoomeh-structure [--apply]");
            return 2;
        }

        using var stopping = new CancellationTokenSource();
        ConsoleCancelEventHandler handler = (_, e) => { e.Cancel = true; stopping.Cancel(); };
        Console.CancelKeyPress += handler;
        try
        {
            var options = new DbContextOptionsBuilder<MizonDatabaseContext>().UseSqlServer(connectionString).Options;
            await using var database = new MizonDatabaseContext(options);
            var (filePublicId, stored, missing) = await new ArezoomehMusicFileStructureSeedOperation(database)
                .RunAsync(apply, stopping.Token);
            var countLabel = apply ? "inserted" : "missing";
            Console.WriteLine($"Arezoomeh music file {filePublicId:D}: {stored} stored, {missing} {countLabel}.");
            return 0;
        }
        finally
        {
            Console.CancelKeyPress -= handler;
        }
    }
}
