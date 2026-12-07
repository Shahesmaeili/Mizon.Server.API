namespace Mizon.Server.Logic.Responses.Musics;

public sealed class MusicTabMusicsResponse : IApiResponse
{
    public List<MusicTabMusicItemResponse> Musics { get; set; } = [];
}

public sealed class MusicTabMusicItemResponse
{
    public Guid PublicId { get; set; }
    public string Title { get; set; } = null!;
    public string? PersianTitle { get; set; }
    public int LikesCount { get; set; }
    public Guid? CoverMediaPublicId { get; set; }
    public double? DurationSeconds { get; set; }
    public string? GenreTitle { get; set; }
    public string? PersianGenreTitle { get; set; }
    public List<MusicTabContributorItemResponse> Contributors { get; set; } = [];
}

public sealed class MusicTabContributorItemResponse
{
    public Guid? PersonPublicId { get; set; }
    public Guid? ProfileMediaPublicId { get; set; }
    public bool? IsVocal { get; set; }
    public string FirstName { get; set; } = null!;
    public string LastName { get; set; } = null!;
}
