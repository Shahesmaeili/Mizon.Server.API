namespace Mizon.Server.Logic.Operations.Musics;

public sealed class MusicLyricOperation(MizonDatabaseContext mizonDatabaseContext)
    : IApiOperation<MusicLyricRequest, MusicLyricResponse>
{
    public async Task<BaseApiResponse<MusicLyricResponse>> HandleAsync(BaseApiRequest<MusicLyricRequest> request, RequestMetadata? requestMetadata, CancellationToken cancellationToken)
    {
        var music = await mizonDatabaseContext.Musics
              .AsNoTracking()
              .Where(m => m.PublicId == request.Content!.MusicPublicId)
              .Select(m => new
              {
                  m.Id,
                  OriginalLanguageId = m.MusicLanguages.OrderBy(language => language.Id)
                      .Select(language => (byte?)language.LanguageId).FirstOrDefault(),
              })
              .FirstOrDefaultAsync(cancellationToken);

        if (music is null)
        {
            return new()
            {
                Error = new()
                {
                    Code = OperationErrorCodes.Musics.MusicNotFound
                }
            };
        }


        var musicLyricLanguageResponses = await mizonDatabaseContext.MusicLyrics
           .AsNoTracking()
           .Where(m => m.MusicId == music.Id)
           .OrderBy(m => m.Id)
           .Select(m => new
           {
               MusicLyricPublicId = m.PublicId,
               m.LanguageId,
               LanguagePublicId = m.Language!.PublicId,
               LanguageTitle = m.Language.Title,
               LanguagePersianTitle = m.Language.PersianTitle,
           })
           .ToListAsync(cancellationToken);


        return new()
        {
            Content = new()
            {
                OriginalMusicLyricPublicId = musicLyricLanguageResponses
                    .FirstOrDefault(lyric => lyric.LanguageId == music.OriginalLanguageId)?.MusicLyricPublicId
                    ?? musicLyricLanguageResponses.FirstOrDefault()?.MusicLyricPublicId,
                MusicLyricLanguages = musicLyricLanguageResponses.Select(lyric => new MusicLyricLanguageResponse
                {
                    MusicLyricPublicId = lyric.MusicLyricPublicId,
                    LanguagePublicId = lyric.LanguagePublicId,
                    LanguageTitle = lyric.LanguageTitle,
                    LanguagePersianTitle = lyric.LanguagePersianTitle
                }).ToList()
            }
        };
    }
}