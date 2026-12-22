namespace Mizon.Server.Logic.Operations.Musics;

public sealed class MusicAlbumDetailsOperation(MizonDatabaseContext database)
    : IApiOperation<MusicAlbumDetailsRequest, MusicAlbumDetailsResponse>
{
    public async Task<BaseApiResponse<MusicAlbumDetailsResponse>> HandleAsync(
        BaseApiRequest<MusicAlbumDetailsRequest> request, RequestMetadata? metadata, CancellationToken token)
    {
        const int pageSize = 24;
        var input = request.Content!;
        var album = await database.MusicAlbums.AsNoTracking()
            .Where(item => item.PublicId == input.AlbumPublicId)
            .Select(item => new { item.Id, item.Title, item.PersianTitle })
            .SingleOrDefaultAsync(token);
        if (album is null) return new() { Error = new() { Code = OperationErrorCodes.Musics.MusicNotFound } };

        var tracks = database.Musics.AsNoTracking().Where(track => track.IsActive)
            .Where(track => track.MusicAlbumId == album.Id);
        var videos = database.MusicVideos.AsNoTracking().Where(video => video.IsActive)
            .Where(video => video.Music!.IsActive && video.Music.MusicAlbumId == album.Id);
        int start = input.Page * pageSize;
        var ids = await tracks.OrderBy(track => track.Id).Skip(start).Take(pageSize)
            .Select(track => track.Id).ToListAsync(token);
        var cards = await MusicTabMusicResponseFactory.CreateAsync(database, ids, token, activeOnly: true);
        var videoItems = await videos.OrderBy(video => video.MusicId).ThenBy(video => video.Id)
            .Skip(start).Take(pageSize)
            .Select(video => new MusicAlbumVideoItem(video.Music!.PublicId, video.Music.Title, video.Music.PersianTitle,
                new MusicVideoResponse
                {
                    PublicId = video.PublicId,
                    MediaPublicId = video.Media!.PublicId,
                    CoverMediaPublicId = video.CoverMedia != null ? video.CoverMedia.PublicId :
                        video.Music.MusicCover != null ? video.Music.MusicCover.Media!.PublicId : null
                })).ToListAsync(token);
        var musicCount = await tracks.CountAsync(token);
        var videoCount = await videos.CountAsync(token);
        var cover = await tracks.Where(track => track.MusicCover != null).OrderBy(track => track.Id)
            .Select(track => (Guid?)track.MusicCover!.Media!.PublicId).FirstOrDefaultAsync(token);

        return new()
        {
            Content = new()
            {
                Title = album.Title, PersianTitle = album.PersianTitle, CoverMediaPublicId = cover,
                MusicCount = musicCount, VideoCount = videoCount,
                HasNextPage = start + pageSize < Math.Max(musicCount, videoCount),
                Musics = cards.Content!.Musics, Videos = videoItems
            }
        };
    }
}
