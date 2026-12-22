using System.Collections.Frozen;
using Mizon.Server.Logic.Operations.Persons;
using Mizon.Server.Logic.Operations.Medias;

namespace Mizon.Server.API.Caching;

public enum ResponseCacheDomain
{
    MusicContent, MusicCounters, MusicReactions, MusicComments, Playlists,
    Stories, Profiles, Following, Relationships, Taxonomies, Identity, MusicViewHistory, MusicListening,
    MusicLikes, StoryEngagement, StoryViewer
}

public sealed record ResponseCacheRule(Type OperationType, TimeSpan Duration, bool Shared, ResponseCacheDomain[] Domains,
    bool VaryByDevice = true);

public static class ResponseCacheCatalog
{
    // Explicit opt-in: GET is not proof that an operation has no side effects,
    // and this API also has five read-only POST routes.
    private static readonly FrozenDictionary<string, ResponseCacheRule> Reads = new Dictionary<string, ResponseCacheRule>(StringComparer.OrdinalIgnoreCase)
    {
        ["GET /Clients/Me"] = User<MeOperation>(15, ResponseCacheDomain.Profiles),
        ["GET /Clients/WindowsExplorerMenu"] = User<WindowsExplorerMenuOperation>(60) with { VaryByDevice = false },
        ["GET /Clients/ClientProfile"] = User<ClientProfileOperation>(30, ResponseCacheDomain.Profiles, ResponseCacheDomain.Relationships),
        ["GET /Clients/ClientMoodTypes"] = MoodCatalog<ClientMoodTypesOperation>(),
        ["GET /Clients/ClientMoodPreviews"] = MoodCatalog<ClientMoodPreviewsOperation>(),
        ["POST /Clients/FollowingActivities"] = User<FollowingActivitiesOperation>(5, ResponseCacheDomain.Following, ResponseCacheDomain.MusicContent, ResponseCacheDomain.Profiles, ResponseCacheDomain.Relationships),
        ["GET /Musics/Music"] = User<MusicOperation>(10, ResponseCacheDomain.MusicContent, ResponseCacheDomain.MusicCounters),
        ["GET /Musics/MusicViewTrend"] = Shared<MusicViewTrendOperation>(30, ResponseCacheDomain.MusicContent,
            ResponseCacheDomain.MusicCounters, ResponseCacheDomain.MusicComments),
        ["GET /Musics/MusicViewHistory"] = Shared<MusicViewHistoryOperation>(30, ResponseCacheDomain.MusicContent, ResponseCacheDomain.MusicViewHistory) with { VaryByDevice = false },
        ["GET /Musics/MusicCommentInsights"] = Shared<MusicCommentInsightsOperation>(20, ResponseCacheDomain.MusicContent, ResponseCacheDomain.MusicComments),
        ["GET /Musics/MusicListeningInsights"] = Shared<MusicListeningInsightsOperation>(30, ResponseCacheDomain.MusicContent, ResponseCacheDomain.MusicListening),
        ["GET /Musics/MusicPlaylistInsights"] = User<MusicPlaylistInsightsOperation>(15, ResponseCacheDomain.Playlists, ResponseCacheDomain.Relationships, ResponseCacheDomain.MusicContent) with { VaryByDevice = false },
        ["GET /Musics/MusicPulseInsights"] = Shared<MusicPulseInsightsOperation>(120, ResponseCacheDomain.MusicContent),
        ["GET /Musics/MusicContributors"] = Shared<MusicContributorOperation>(300, ResponseCacheDomain.MusicContent, ResponseCacheDomain.Profiles),
        ["GET /Musics/MusicFile"] = Shared<MusicFileOperation>(120, ResponseCacheDomain.MusicContent) with { VaryByDevice = false },
        ["GET /Musics/MusicStemMix"] = Shared<MusicStemMixOperation>(300, ResponseCacheDomain.MusicContent) with { VaryByDevice = false },
        ["GET /Musics/MusicVoiceVariants"] = User<MusicVoiceVariantsOperation>(15, ResponseCacheDomain.MusicContent) with { VaryByDevice = false },
        ["GET /Musics/MusicFileWaveform"] = Shared<MusicFileWaveformOperation>(3600, ResponseCacheDomain.MusicContent),
        ["GET /Musics/MusicFileStructures"] = Shared<MusicFileStructuresOperation>(300, ResponseCacheDomain.MusicContent) with { VaryByDevice = false },
        ["GET /Musics/MusicLyric"] = Shared<MusicLyricOperation>(3600, ResponseCacheDomain.MusicContent),
        ["GET /Musics/MusicLyricLine"] = Shared<MusicLyricLineOperation>(3600, ResponseCacheDomain.MusicContent),
        ["GET /Musics/MusicReactions"] = User<MusicReactionsOperation>(5, ResponseCacheDomain.MusicReactions, ResponseCacheDomain.MusicContent),
        ["GET /Musics/MusicReactionTypes"] = Shared<MusicReactionTypesOperation>(3600, ResponseCacheDomain.Taxonomies),
        ["GET /Musics/MusicGenreTypes"] = Shared<MusicGenreTypesOperation>(300, ResponseCacheDomain.MusicContent, ResponseCacheDomain.Taxonomies),
        // These active catalog rows include aggregate likes, but no account or playback state.
        ["GET /Musics/MusicAlbumDetails"] = Shared<MusicAlbumDetailsOperation>(300, ResponseCacheDomain.MusicContent,
            ResponseCacheDomain.MusicLikes, ResponseCacheDomain.Profiles) with { VaryByDevice = false },
        ["GET /Musics/MusicAlbumMusics"] = Shared<MusicAlbumMusicsOperation>(300, ResponseCacheDomain.MusicContent,
            ResponseCacheDomain.MusicLikes, ResponseCacheDomain.Profiles, ResponseCacheDomain.Taxonomies) with { VaryByDevice = false },
        ["GET /Musics/MusicContributorMusics"] = Shared<MusicContributorMusicsOperation>(180, ResponseCacheDomain.MusicContent,
            ResponseCacheDomain.MusicLikes, ResponseCacheDomain.Profiles, ResponseCacheDomain.Taxonomies) with { VaryByDevice = false },
        ["GET /Musics/MusicComments"] = User<MusicCommentsOperation>(15, ResponseCacheDomain.MusicComments, ResponseCacheDomain.Profiles, ResponseCacheDomain.MusicContent),
        ["GET /Musics/MusicCommentTagSearch"] = User<MusicCommentTagSearchOperation>(20, ResponseCacheDomain.Profiles, ResponseCacheDomain.MusicContent, ResponseCacheDomain.Relationships),
        ["GET /Persons/FeaturedPersons"] = User<FeaturedPersonsOperation>(15, ResponseCacheDomain.MusicContent, ResponseCacheDomain.MusicCounters, ResponseCacheDomain.Profiles, ResponseCacheDomain.Relationships, ResponseCacheDomain.Following),
        ["GET /Persons/PersonProfile"] = User<PersonProfileOperation>(15, ResponseCacheDomain.MusicContent, ResponseCacheDomain.MusicCounters, ResponseCacheDomain.Profiles, ResponseCacheDomain.Relationships),
        ["GET /Persons/PersonMusics"] = User<PersonMusicsOperation>(15, ResponseCacheDomain.MusicContent, ResponseCacheDomain.MusicCounters, ResponseCacheDomain.Profiles, ResponseCacheDomain.Relationships),
        ["POST /Musics/MusicPlaylists"] = User<MusicPlaylistsOperation>(10, ResponseCacheDomain.Playlists, ResponseCacheDomain.MusicContent),
        ["POST /Musics/MusicLibrary"] = User<MusicLibraryOperation>(10, ResponseCacheDomain.Playlists, ResponseCacheDomain.MusicContent),
        ["POST /Musics/MusicPlaylistDetails"] = User<MusicPlaylistDetailsOperation>(10, ResponseCacheDomain.Playlists, ResponseCacheDomain.MusicContent, ResponseCacheDomain.MusicCounters, ResponseCacheDomain.Profiles, ResponseCacheDomain.Relationships),
        ["POST /Musics/MusicFeatures"] = User<MusicFeaturesOperation>(10, ResponseCacheDomain.MusicContent, ResponseCacheDomain.MusicCounters, ResponseCacheDomain.Profiles),
        ["GET /Stories/Stories"] = User<StoriesOperation>(30, ResponseCacheDomain.Stories, ResponseCacheDomain.StoryViewer,
            ResponseCacheDomain.Profiles, ResponseCacheDomain.Relationships),
        ["GET /Stories/MusicStories"] = User<MusicStoriesOperation>(30, ResponseCacheDomain.Stories, ResponseCacheDomain.StoryViewer,
            ResponseCacheDomain.Profiles, ResponseCacheDomain.Relationships),
        ["GET /Stories/StoryDetails"] = User<StoryDetailsOperation>(15, ResponseCacheDomain.Stories, ResponseCacheDomain.StoryEngagement,
            ResponseCacheDomain.Profiles, ResponseCacheDomain.Relationships, ResponseCacheDomain.MusicContent),
        ["GET /Medias/Media"] = Shared<MediaOperation>(120, ResponseCacheDomain.MusicContent) with { VaryByDevice = false },
        // Search streams, live sessions, byte ranges and the current peer
        // manifest remain on their normal transport/authorization paths.
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenDictionary<Type, ResponseCacheDomain[]> Writes = new Dictionary<Type, ResponseCacheDomain[]>
    {
        // Login and registration establish fresh identity keys.
        [typeof(LoginOperation)] = [],
        [typeof(RegisterOperation)] = [],
        [typeof(LogoutOperation)] = [ResponseCacheDomain.Identity],
        [typeof(PersonFollowOperation)] = [ResponseCacheDomain.Relationships],
        [typeof(TerminateSessionOperation)] = [],
        [typeof(TerminateOtherSessionsOperation)] = [],
        [typeof(UpdateSessionInactivityOperation)] = [],
        [typeof(ConfirmSessionOperation)] = [],
        [typeof(ClientMoodOperation)] = [ResponseCacheDomain.Profiles],
        [typeof(MusicLikeOperation)] = [ResponseCacheDomain.MusicCounters, ResponseCacheDomain.MusicLikes, ResponseCacheDomain.Following],
        [typeof(MusicViewOperation)] = [ResponseCacheDomain.MusicCounters, ResponseCacheDomain.MusicViewHistory],
        [typeof(MusicPlayOperation)] = [ResponseCacheDomain.Following, ResponseCacheDomain.MusicCounters, ResponseCacheDomain.MusicListening],
        [typeof(MusicReactionOperation)] = [ResponseCacheDomain.MusicReactions, ResponseCacheDomain.Following],
        [typeof(MusicCommentCreateOperation)] = [ResponseCacheDomain.MusicComments, ResponseCacheDomain.Following],
        [typeof(MusicCommentVoteOperation)] = [ResponseCacheDomain.MusicComments],
        [typeof(MusicPlaylistCreateOperation)] = [ResponseCacheDomain.Playlists, ResponseCacheDomain.Following],
        [typeof(MusicPlaylistMembershipOperation)] = [ResponseCacheDomain.Playlists, ResponseCacheDomain.Following],
        [typeof(StoryCreateOperation)] = [ResponseCacheDomain.Stories, ResponseCacheDomain.Following],
        [typeof(StoryViewOperation)] = [ResponseCacheDomain.StoryViewer, ResponseCacheDomain.StoryEngagement, ResponseCacheDomain.Following],
        [typeof(StoryLikeOperation)] = [ResponseCacheDomain.StoryEngagement],
    }.ToFrozenDictionary();

    public static ResponseCacheRule? GetRule(HttpContext context) =>
        context.GetEndpoint() is RouteEndpoint route
            ? Reads.GetValueOrDefault($"{context.Request.Method} {route.RoutePattern.RawText}") : null;

    public static ResponseCacheDomain[]? GetInvalidatedDomains(Type operation) => Writes.GetValueOrDefault(operation);

    private static ResponseCacheRule User<T>(int seconds, params ResponseCacheDomain[] domains) =>
        new(typeof(T), TimeSpan.FromSeconds(seconds), false, [.. domains, ResponseCacheDomain.Identity]);
    private static ResponseCacheRule Shared<T>(int seconds, params ResponseCacheDomain[] domains) =>
        new(typeof(T), TimeSpan.FromSeconds(seconds), true, domains);
    private static ResponseCacheRule MoodCatalog<T>() =>
        new(typeof(T), TimeSpan.FromMinutes(30), true, [ResponseCacheDomain.Taxonomies], VaryByDevice: false);
}
