using Mizon.Server.API.Endpoints.Musics;

namespace Mizon.Server.API.Endpoints;

internal sealed class MusicEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        new MusicContributors().Map(app);
        new Music().Map(app);
        new MusicSuggestion().Map(app);
        new MusicViewTrend().Map(app);
        new MusicInsights().Map(app);
        new MusicFileWaveform().Map(app);
        new MusicFileStructures().Map(app);
        new MusicFile().Map(app);
        new MusicStemMix().Map(app);
        new MusicLyric().Map(app);
        new MusicLyricLine().Map(app);
        new MusicReaction().Map(app); 
        new MusicView().Map(app);
        new MusicPlay().Map(app);
        new MusicReactions().Map(app);
        new MusicReactionTypes().Map(app);
        new MusicGenreTypes().Map(app);
        new MusicAlbumDetails().Map(app);
        new MusicAlbumMusics().Map(app);
        new MusicContributorMusics().Map(app);
        new MusicComments().Map(app);
        new MusicCommentCreate().Map(app);
        new MusicCommentVote().Map(app);
        new MusicCommentTagSearch().Map(app);
        new MusicPlaylists().Map(app);
        new MusicLibrary().Map(app);
        new MusicFeatures().Map(app);
        new MusicLike().Map(app);
        new MusicPlaylistDetails().Map(app);
        new MusicPlaylistMembership().Map(app);
        new MusicPlaylistCreate().Map(app);
    }
}
