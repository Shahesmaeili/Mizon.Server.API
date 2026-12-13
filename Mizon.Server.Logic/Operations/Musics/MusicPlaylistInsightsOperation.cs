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
            .Select(track => new
            {
                Total = memberships.Count(item => item.MusicId == track.Id),
                Recent = memberships.Where(item => item.MusicId == track.Id)
                    .OrderByDescending(item => item.CreateDateTime).ThenByDescending(item => item.Id)
                    .Take(5)
                    .Select(item => new MusicPlaylistInsightItem(item.MusicPlaylist!.PublicId, item.MusicPlaylist.Title, item.CreateDateTime))
                    .ToArray()
            })
            .FirstOrDefaultAsync(token);

        return result is null ? MusicInsightTracks.NotFound<MusicPlaylistInsightsResponse>() :
            new() { Content = new(result.Total, result.Recent.FirstOrDefault()) { Recent = result.Recent } };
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
