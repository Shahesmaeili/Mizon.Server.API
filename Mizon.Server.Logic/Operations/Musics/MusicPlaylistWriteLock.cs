using Microsoft.Data.SqlClient;

namespace Mizon.Server.Logic.Operations.Musics;

internal static class MusicPlaylistWriteLock
{
    public static async Task AcquireAsync(MizonDatabaseContext context, int clientId, CancellationToken cancellationToken)
    {
        if (context.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Playlist writes require an active transaction.");

        // Update the existing owner row without changing its metadata. Competing
        // playlist writers take the same database write lock across API instances.
        var originalTimeout = context.Database.GetCommandTimeout();
        context.Database.SetCommandTimeout(originalTimeout is > 0 and < 10 ? originalTimeout : 10);
        try
        {
            await context.Clients
                .Where(client => client.Id == clientId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(client => client.UpdateDateTime,
                    client => client.UpdateDateTime), cancellationToken);
        }
        catch (SqlException exception) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("Playlist write was canceled.", exception, cancellationToken);
        }
        finally
        {
            context.Database.SetCommandTimeout(originalTimeout);
        }
    }
}
