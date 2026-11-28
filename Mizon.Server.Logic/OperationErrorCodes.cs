namespace Mizon.Server.Logic;

internal static class OperationErrorCodes
{
    public const int InvalidInput = 9000;
    public const int InvalidSession = 4600;
    public const int InvalidInactivity = 4604;

    internal static class Clients
    {
        public const int ClientSessionNotFound = 20000;
        public const int InvalidRegistration = 21000;
        public const int UsernameUnavailable = 21001;
        public const int EmailUnavailable = 21002;
        public const int RegistrationTemporarilyUnavailable = 21003;
        public const int InvalidFollowingActivitiesRequest = 21004;
        public const int InvalidClientMood = 21005;
    }


    internal static class Musics
    {
        public const int MusicNotFound = 10000;
        public const int MusicNotActive = 10001;
        public const int MusicFileNotFound = 10002;
        public const int MusicLyricNotFound = 10003;
        public const int MusicReactionTypeNotFound = 10004;
        public const int MusicPlaylistNotFound = 10005;
        public const int InvalidMusicPlaylistTitle = 10006;
        public const int InvalidMusicPlaylistCursor = 10007;
        public const int InvalidMusicPlayRequest = 10008;
        public const int InvalidMusicCommentRequest = 10009;
        public const int MusicCommentNotFound = 10010;

    }

    internal static class Persons
    {
        public const int NotFound = 40000;
        public const int InvalidRequest = 40001;
        public const int InvalidCursor = 40002;
        public const int SelfFollow = 40003;
        public const int FollowConflict = 40004;
    }

    internal static class Medias
    {
        public const int MediaNotFound = 30000;

    }

}
