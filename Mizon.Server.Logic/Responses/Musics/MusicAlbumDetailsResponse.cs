namespace Mizon.Server.Logic.Responses.Musics;

public sealed class MusicAlbumDetailsResponse : IApiResponse
{
    public string Title { get; set; } = string.Empty;
    public string? PersianTitle { get; set; }
    public Guid? CoverMediaPublicId { get; set; }
    public int MusicCount { get; set; }
    public int VideoCount { get; set; }
    public bool HasNextPage { get; set; }
    public List<MusicTabMusicItemResponse> Musics { get; set; } = [];
    public List<MusicAlbumVideoItem> Videos { get; set; } = [];
}

public sealed record MusicAlbumVideoItem(Guid MusicPublicId, string Title, string? PersianTitle, MusicVideoResponse Video);
