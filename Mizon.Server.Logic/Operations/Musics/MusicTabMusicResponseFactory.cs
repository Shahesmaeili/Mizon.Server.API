namespace Mizon.Server.Logic.Operations.Musics;

internal static class MusicTabMusicResponseFactory
{
    // The catalog seeds these two distinct vocal roles in MusicContributorTypeConfiguration.
    internal const byte LeadVocal = 1;
    internal const byte FeaturedVocal = 2;

    public static async Task<BaseApiResponse<MusicTabMusicsResponse>> CreateAsync(MizonDatabaseContext mizonDatabaseContext,
        List<int> musicIds, CancellationToken cancellationToken, bool activeOnly = false, bool includeDiscoveryMetadata = false)
    {
        if (musicIds.Count == 0)
            return new() { Content = new() };

        var query = mizonDatabaseContext.Musics.AsNoTracking().Where(m => musicIds.Contains(m.Id));
        if (activeOnly) query = query.Where(m => m.IsActive);
        var musicRows = await query.OrderByDescending(m => m.Id)
            .Select(m => new
            {
                m.Id,
                PublicId = m.PublicId,
                Title = m.Title,
                PersianTitle = m.PersianTitle,
                LikesCount = m.MusicLikes.Count,
                CoverMediaPublicId = m.MusicCover == null ? (Guid?)null : m.MusicCover.Media!.PublicId,
                Duration = includeDiscoveryMetadata
                    ? m.MusicFiles.OrderBy(file => file.Id).Select(file => (TimeSpan?)file.Duration).FirstOrDefault() : null,
                GenreTitle = includeDiscoveryMetadata
                    ? m.MusicGenres.OrderBy(genre => genre.Id).Select(genre => genre.MusicGenreType!.Title).FirstOrDefault() : null,
                PersianGenreTitle = includeDiscoveryMetadata
                    ? m.MusicGenres.OrderBy(genre => genre.Id).Select(genre => genre.MusicGenreType!.PersianTitle).FirstOrDefault() : null
            })
            .ToListAsync(cancellationToken);

        var contributors = await mizonDatabaseContext.MusicContributors
            .AsNoTracking()
            .Where(mc => musicIds.Contains(mc.MusicId))
            .OrderBy(mc => mc.Id)
            .Select(mc => new
            {
                mc.MusicId,
                mc.Person!.FirstName,
                mc.Person.LastName,
                PersonPublicId = includeDiscoveryMetadata ? (Guid?)mc.Person.PublicId : null,
                ProfileMediaPublicId = includeDiscoveryMetadata && mc.Person.ProfileMedia != null
                    ? mc.Person.ProfileMedia.PublicId : (Guid?)null,
                IsVocal = includeDiscoveryMetadata
                    ? (bool?)(mc.MusicContributorTypeId == LeadVocal || mc.MusicContributorTypeId == FeaturedVocal) : null
            })
            .ToListAsync(cancellationToken);

        var contributorsByMusicId = contributors
            .GroupBy(contributor => contributor.MusicId)
            .ToDictionary(
                group => group.Key,
                group => group.Select(contributor => new MusicTabContributorItemResponse
                {
                    FirstName = contributor.FirstName,
                    LastName = contributor.LastName,
                    PersonPublicId = contributor.PersonPublicId,
                    ProfileMediaPublicId = contributor.ProfileMediaPublicId,
                    IsVocal = contributor.IsVocal
                }).ToList());

        var musics = musicRows.Select(music => new MusicTabMusicItemResponse
        {
            PublicId = music.PublicId,
            Title = music.Title,
            PersianTitle = music.PersianTitle,
            LikesCount = music.LikesCount,
            CoverMediaPublicId = music.CoverMediaPublicId,
            DurationSeconds = music.Duration?.TotalSeconds,
            GenreTitle = music.GenreTitle,
            PersianGenreTitle = music.PersianGenreTitle,
            Contributors = contributorsByMusicId.GetValueOrDefault(music.Id) ?? []
        }).ToList();

        return new()
        {
            Content = new()
            {
                Musics = musics
            }
        };
    }
}
