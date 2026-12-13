namespace Mizon.Server.Logic.Operations.Musics;

public sealed class MusicPlaylistInsightsOperation(MizonDatabaseContext database)
    : IApiOperation<MusicInsightRequest, MusicPlaylistInsightsResponse>
{
    public async Task<BaseApiResponse<MusicPlaylistInsightsResponse>> HandleAsync(BaseApiRequest<MusicInsightRequest> request,
        RequestMetadata? metadata, CancellationToken token)
    {
        if (metadata?.ClientId is not int clientId)
            return new() { Error = new() { Code = OperationErrorCodes.Clients.ClientSessionNotFound } };

        var owners = MusicPlaylistVisibility.FollowedOwners(database, clientId);
        var memberships = database.MusicPlaylistMusics.AsNoTracking()
            .Where(item => item.MusicPlaylist!.ClientId != clientId && owners.Contains(item.MusicPlaylist.ClientId));

        var result = await MusicInsightTracks.Active(database, request.Content!.MusicPublicId)
            .Select(track => new MusicPlaylistInsightsResponse(
                memberships.Count(item => item.MusicId == track.Id),
                memberships.Where(item => item.MusicId == track.Id)
                    .OrderByDescending(item => item.CreateDateTime).ThenByDescending(item => item.Id)
                    .Select(item => new MusicPlaylistInsightItem(item.MusicPlaylist!.PublicId, item.MusicPlaylist.Title, item.CreateDateTime))
                    .FirstOrDefault()))
            .FirstOrDefaultAsync(token);

        return result is null ? MusicInsightTracks.NotFound<MusicPlaylistInsightsResponse>() : new() { Content = result };
    }
}

internal static class MusicPlaylistVisibility
{
    internal static IQueryable<int> FollowedOwners(MizonDatabaseContext database, int clientId) =>
        database.ClientFollows.AsNoTracking()
            .Where(follow => follow.FollowerClientId == clientId && follow.FollowDateTime != null &&
                follow.EndDateTime == null && follow.FollowedClientId != null)
            .Select(follow => follow.FollowedClientId!.Value);
}
