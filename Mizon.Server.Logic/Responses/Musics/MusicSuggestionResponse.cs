namespace Mizon.Server.Logic.Responses.Musics;

public sealed class MusicSuggestionResponse : IApiResponse
{
    public Guid MusicPublicId { get; set; }
    public Guid AudioMediaPublicId { get; set; }
    public Guid? CoverMediaPublicId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? PersianTitle { get; set; }
    public string? Artist { get; set; }
    public string? GenreTitle { get; set; }
    public string? PersianGenreTitle { get; set; }
    public TimeSpan Duration { get; set; }
    public float[] Waveform { get; set; } = [];
}
