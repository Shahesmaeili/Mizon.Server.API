using System.Net.Mail;
using System.Text.Unicode;
using Mizon.Server.Logic.Requests.Medias;
using Mizon.Server.Logic.Requests.Persons;

namespace Mizon.Server.Logic;

/// <summary>Checks the request contract without resolving an operation or accessing storage.</summary>
public static class OperationInputValidation
{

    private const int MaxStoryWidgets = 32;
    private const int MaxPlaylistMemberships = 512;
    private const int MaxSearchLength = 256;

    public static BaseApiError? Validate<TRequest>(TRequest? input, RequestMetadata? metadata)
        where TRequest : IApiRequest => input switch
    {
        LoginRequest login => ValidateLogin(login, metadata),
        RegisterRequest registration => RegisterOperation.ValidateInput(registration, out _, out _) ?? ValidateDeviceInformation(metadata),
        ClientProfileRequest request => RequiredId(request.ClientPublicId, 400),
        FindClientIdRequest request => RequiredId(request.ClientPublicId, 400),
        ClientMoodRequest request => OptionalId(request.ClientMoodTypePublicId, OperationErrorCodes.Clients.InvalidClientMood),
        ClientMoodPreviewsRequest request => HasValidMoodPreviews(request) ? null : Error(OperationErrorCodes.Clients.InvalidClientMood),
        FollowingActivitiesRequest request => request.PageSize is >= 1 and <= 40 && FollowingActivitiesOperation.IsValidFilter(request)
            ? null : Error(OperationErrorCodes.Clients.InvalidFollowingActivitiesRequest),
        ConfirmSessionRequest request => RequiredId(request.SessionPublicId, OperationErrorCodes.InvalidSession),
        TerminateSessionRequest request => RequiredId(request.SessionPublicId, OperationErrorCodes.InvalidSession),
        UpdateSessionInactivityRequest request => request.InactivityDays is 0 or 7 or 30 or 90 or 180 or 365
            ? null : Error(OperationErrorCodes.InvalidInactivity),

        MediaRequest request => RequiredId(request.MediaPublicId, OperationErrorCodes.Medias.MediaNotFound),

        MusicRequest request => RequiredMusic(request.MusicPublicId),
        MusicSuggestionRequest request => OptionalId(request.ExcludeMusicPublicId, OperationErrorCodes.InvalidInput),
        MusicAlbumDetailsRequest request => request.Page is < 0 or > 10000
            ? Error(OperationErrorCodes.InvalidInput) : RequiredMusic(request.AlbumPublicId),
        MusicAlbumMusicsRequest request => RequiredMusic(request.MusicPublicId),
        MusicContributorMusicsRequest request => RequiredMusic(request.MusicPublicId),
        MusicContributorRequest request => RequiredMusic(request.MusicPublicId),
        MusicFileRequest request => RequiredMusic(request.MusicPublicId),
        MusicFileWaveformRequest request => RequiredId(request.MusicFilePublicId, OperationErrorCodes.Musics.MusicFileNotFound),
        MusicFileStructuresRequest request => RequiredId(request.MusicFilePublicId, OperationErrorCodes.Musics.MusicFileNotFound),
        MusicLyricRequest request => RequiredMusic(request.MusicPublicId),
        MusicLyricLineRequest request => RequiredId(request.MusicLyricPublicId, OperationErrorCodes.Musics.MusicLyricNotFound),
        MusicLikeRequest request => RequiredMusic(request.MusicPublicId),
        MusicViewRequest request => RequiredMusic(request.MusicPublicId),
        MusicViewTrendRequest request => RequiredMusic(request.MusicPublicId) ??
            (request.Period is "daily" or "monthly" or "yearly" ? null : Error(OperationErrorCodes.InvalidInput)),
        MusicInsightRequest request => RequiredMusic(request.MusicPublicId),
        MusicStemMixRequest request => RequiredMusic(request.MusicPublicId),
        MusicReactionsRequest request => RequiredMusic(request.MusicPublicId),
        MusicReactionRequest request => RequiredMusic(request.MusicPublicId)
            ?? RequiredId(request.MusicReactionTypePublicId, OperationErrorCodes.Musics.MusicReactionTypeNotFound),
        MusicPlayRequest request => RequiredId(request.MusicPublicId, OperationErrorCodes.Musics.InvalidMusicPlayRequest)
            ?? RequiredId(request.PlaybackPublicId, OperationErrorCodes.Musics.InvalidMusicPlayRequest),
        MusicFeaturesRequest request => request.Limit is >= 1 and <= 12 ? null : Error(OperationErrorCodes.InvalidInput),
        MusicLibraryRequest request => ValidateLibrary(request),
        MusicPlaylistsRequest request => OptionalId(request.MusicPublicId, OperationErrorCodes.Musics.MusicNotFound),
        MusicPlaylistDetailsRequest request => ValidatePlaylistDetails(request),
        MusicPlaylistCreateRequest request => request.Title.AsSpan().Trim().Length is > 0 and <= 60
            ? RequiredMusic(request.MusicPublicId) : Error(OperationErrorCodes.Musics.InvalidMusicPlaylistTitle),
        MusicPlaylistMembershipRequest request => ValidatePlaylistMembership(request),
        MusicCommentsRequest request => ValidateComments(request),
        MusicCommentCreateRequest request => ValidateCommentCreate(request),
        MusicCommentTagSearchRequest request => MusicCommentTags.IsSupported(request.Type) &&
            request.Query.AsSpan().Trim().Length is >= 2 and <= 80 ? null : Error(OperationErrorCodes.Musics.InvalidMusicCommentRequest),
        MusicCommentVoteRequest request => request.MusicPublicId != Guid.Empty && request.MusicCommentPublicId != Guid.Empty &&
            request.Vote is >= -1 and <= 1 ? null : Error(OperationErrorCodes.Musics.InvalidMusicCommentRequest),

        FeaturedPersonsRequest request => request.TypeCode?.Trim().ToLowerInvariant() is "music" or "movies" or "series"
            ? null : Error(OperationErrorCodes.Persons.InvalidRequest),
        PersonProfileRequest request => RequiredId(request.PersonPublicId, OperationErrorCodes.Persons.InvalidRequest),
        PersonMusicsRequest request => RequiredId(request.PersonPublicId, OperationErrorCodes.Persons.InvalidRequest)
            ?? OptionalId(request.BeforeMusicPublicId, OperationErrorCodes.Persons.InvalidCursor),
        PersonFollowRequest request => request.Following.HasValue
            ? RequiredId(request.PersonPublicId, OperationErrorCodes.Persons.InvalidRequest)
            : Error(OperationErrorCodes.Persons.InvalidRequest),

        GlobalSearchRequest request => request.Query is { Length: <= MaxSearchLength } ? null : Error(OperationErrorCodes.InvalidInput),

        StoryRequest request => RequiredId(request.StoryPublicId, 11000),
        StoryLikeRequest request => RequiredId(request.StoryPublicId, 11000),
        MusicStoriesRequest request => RequiredMusic(request.MusicPublicId),
        StoriesRequest request => OptionalId(request.StoryPublicId, 11000)
            ?? OptionalId(request.MusicPublicId, OperationErrorCodes.Musics.MusicNotFound),
        StoryCreateRequest request => ValidateStoryCreate(request),

        MeRequest or WindowsExplorerMenuRequest or LogoutRequest or ClientSessionsRequest or TerminateOtherSessionsRequest or ClientMoodTypesRequest
            or MusicGenreTypesRequest or MusicReactionTypesRequest => null,
        null => ValidateMissingContent<TRequest>(),
        _ => Error(OperationErrorCodes.InvalidInput)
    };

    private static BaseApiError? ValidateMissingContent<TRequest>() where TRequest : IApiRequest
    {
        var requestType = typeof(TRequest);
        // These contracts have no content or explicitly default an absent filter.
        if (requestType == typeof(LogoutRequest) || requestType == typeof(MeRequest)
            || requestType == typeof(ClientSessionsRequest) || requestType == typeof(TerminateOtherSessionsRequest)
            || requestType == typeof(ClientMoodTypesRequest) || requestType == typeof(MusicGenreTypesRequest)
            || requestType == typeof(MusicReactionTypesRequest) || requestType == typeof(MusicPlaylistsRequest)
            || requestType == typeof(MusicLibraryRequest) || requestType == typeof(MusicFeaturesRequest)
            || requestType == typeof(FollowingActivitiesRequest) || requestType == typeof(StoriesRequest))
            return null;
        if (requestType == typeof(RegisterRequest)) return RegisterOperation.ValidateInput(null, out _, out _);
        if (requestType == typeof(LoginRequest)) return Error(1001);
        if (requestType == typeof(ClientMoodRequest)) return Error(OperationErrorCodes.Clients.InvalidClientMood);
        if (requestType == typeof(ConfirmSessionRequest) || requestType == typeof(TerminateSessionRequest)) return Error(OperationErrorCodes.InvalidSession);
        if (requestType == typeof(UpdateSessionInactivityRequest)) return Error(OperationErrorCodes.InvalidInactivity);
        return Error(OperationErrorCodes.InvalidInput);
    }

    private static BaseApiError? ValidateLogin(LoginRequest login, RequestMetadata? metadata)
    {
        if (login.Password is not { Length: > 0 and <= 128 }
            || login.Username?.Length > 128 || login.EmailAddress?.Length > 256
            || (string.IsNullOrWhiteSpace(login.Username) && string.IsNullOrWhiteSpace(login.EmailAddress)))
            return Error(1001);
        var isEmail = !string.IsNullOrWhiteSpace(login.EmailAddress);
        var identifier = (isEmail ? login.EmailAddress : login.Username)!;
        if (!Utf16.IsValid(identifier)) return Error(1001);
        try
        {
            var normalized = identifier.Trim().Normalize(NormalizationForm.FormKC);
            if (normalized.Length > (isEmail ? 128 : 64) || normalized.Any(char.IsControl))
                return Error(1001);
            if (isEmail && (!MailAddress.TryCreate(normalized, out var email)
                || !string.Equals(email.Address, normalized, StringComparison.OrdinalIgnoreCase)))
                return Error(1001);
        }
        catch (ArgumentException)
        {
            return Error(1001);
        }

        return ValidateDeviceInformation(metadata);
    }

    private static BaseApiError? ValidateDeviceInformation(RequestMetadata? metadata) =>
        RegisterOperation.HasValidDeviceInformation(metadata)
            ? null : Error(1000, OperationErrorLocalization.DeviceInformationRequired);

    private static bool HasValidMoodPreviews(ClientMoodPreviewsRequest request)
    {
        Span<Guid> ids = stackalloc Guid[ClientMoodPreviewsOperation.MaximumImages];
        return ClientMoodPreviewsOperation.TryParseIds(request.MediaPublicIds, ids, out _);
    }

    private static BaseApiError? ValidateLibrary(MusicLibraryRequest request)
    {
        if (request.PageSize is < 1 or > 50) return Error(OperationErrorCodes.InvalidInput);
        return request.Cursor is null || MusicLibraryOperation.TryReadCursor(request.Cursor, out _, out _)
            ? null : Error(OperationErrorCodes.Musics.InvalidMusicPlaylistCursor);
    }

    private static BaseApiError? ValidatePlaylistDetails(MusicPlaylistDetailsRequest request)
    {
        if (request.PageSize is < 1 or > 100) return Error(OperationErrorCodes.InvalidInput);
        if (request.Cursor is { } cursor && !MusicPlaylistDetailsOperation.TryReadCursor(cursor, out _))
            return Error(OperationErrorCodes.Musics.InvalidMusicPlaylistCursor);
        return RequiredId(request.MusicPlaylistPublicId, OperationErrorCodes.Musics.MusicPlaylistNotFound);
    }

    private static BaseApiError? ValidatePlaylistMembership(MusicPlaylistMembershipRequest request)
    {
        if (request.MusicPlaylistPublicIds is not { Count: <= MaxPlaylistMemberships } ids || ids.Contains(Guid.Empty))
            return Error(OperationErrorCodes.InvalidInput);
        return RequiredMusic(request.MusicPublicId);
    }

    private static BaseApiError? ValidateComments(MusicCommentsRequest request)
    {
        if (request.MusicPublicId == Guid.Empty || request.MusicCommentPublicId == Guid.Empty ||
            request.ParentMusicCommentPublicId == Guid.Empty || request.After == Guid.Empty ||
            request.PageSize is < 1 or > 100 || request.Sort is not (null or "newest" or "oldest" or "likes" or "dislikes") ||
            (request.After is not null && request.PageSize is null) ||
            (request.MusicCommentPublicId is not null && (request.After is not null || request.ParentMusicCommentPublicId is not null)))
            return Error(OperationErrorCodes.Musics.InvalidMusicCommentRequest);
        return null;
    }

    private static BaseApiError? ValidateCommentCreate(MusicCommentCreateRequest request)
    {
        if (request.MusicPublicId == Guid.Empty || request.Text.AsSpan().Trim().Length is < 1 or > 2000 ||
            request.ParentMusicCommentPublicId == Guid.Empty || !MusicCommentTags.HasValidFormat(request.Tags) ||
            (request.Timestamp is { } time && (time < TimeSpan.Zero || time >= TimeSpan.FromDays(1))))
            return Error(OperationErrorCodes.Musics.InvalidMusicCommentRequest);
        return null;
    }

    private static BaseApiError? ValidateStoryCreate(StoryCreateRequest request)
    {
        if (request.Title?.Length > 60 || request.Widgets is not { Count: <= MaxStoryWidgets } widgets)
            return Error(11002);
        if (request.ContentMediaPublicId == Guid.Empty || request.PreviewMediaPublicId == Guid.Empty
            || request.StoryContentTypePublicId == Guid.Empty)
            return Error(11001);
        foreach (var widget in widgets)
        {
            if (widget is null || widget.StoryWidgetTypePublicId == Guid.Empty || widget.StoryWidgetStylePublicId == Guid.Empty
                || widget.MusicPublicId == Guid.Empty || widget.ClientPublicId == Guid.Empty
                || (widget.MusicPublicId is null && widget.ClientPublicId is null)
                || !float.IsFinite(widget.X) || !float.IsFinite(widget.Y) || !float.IsFinite(widget.Rotation)
                || !float.IsFinite(widget.Width) || widget.Width <= 0 || !float.IsFinite(widget.Height) || widget.Height <= 0)
                return Error(11002);
        }
        return null;
    }

    private static BaseApiError? RequiredMusic(Guid id) => RequiredId(id, OperationErrorCodes.Musics.MusicNotFound);
    private static BaseApiError? RequiredId(Guid id, int code) => id == Guid.Empty ? Error(code) : null;
    private static BaseApiError? OptionalId(Guid? id, int code) => id == Guid.Empty ? Error(code) : null;
    private static BaseApiError Error(int code, string? details = null) => new() { Code = code, Details = details ?? string.Empty };
}
