using Mizon.Server.Logic.Requests.Persons;
using Mizon.Server.Logic.Responses.Persons;
﻿using Mizon.Server.Logic.Responses.Medias;
using Mizon.Server.API.Hubs;
using Mizon.Server.Logic.Requests.Medias;
using System.Text.Json.Serialization;

namespace Mizon.Server.API.JsonSerializerContexts;


[JsonSerializable(typeof(BaseApiRequest<FeaturedPersonsRequest>))]
[JsonSerializable(typeof(BaseApiResponse<FeaturedPersonsResponse>))]
[JsonSerializable(typeof(BaseApiRequest<PersonProfileRequest>))]
[JsonSerializable(typeof(BaseApiResponse<PersonProfileResponse>))]
[JsonSerializable(typeof(BaseApiRequest<PersonMusicsRequest>))]
[JsonSerializable(typeof(BaseApiResponse<PersonMusicsResponse>))]
[JsonSerializable(typeof(BaseApiRequest<PersonFollowRequest>))]
[JsonSerializable(typeof(BaseApiResponse<PersonFollowResponse>))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(Guid))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(DateTime))]
[JsonSerializable(typeof(BaseApiRequest<ClientMoodTypesRequest>))]
[JsonSerializable(typeof(BaseApiResponse<ClientMoodTypesResponse>))]
[JsonSerializable(typeof(BaseApiRequest<ClientMoodPreviewsRequest>))]
[JsonSerializable(typeof(BaseApiResponse<ClientMoodPreviewsResponse>))]
[JsonSerializable(typeof(BaseApiRequest<ClientMoodRequest>))]
[JsonSerializable(typeof(BaseApiResponse<ClientMoodResponse>))]
[JsonSerializable(typeof(BaseApiResponse<ClientSessionsResponse>))]
[JsonSerializable(typeof(BaseApiResponse<WindowsExplorerMenuResponse>))]
[JsonSerializable(typeof(BaseApiRequest<TerminateSessionRequest>))]
[JsonSerializable(typeof(BaseApiRequest<TerminateOtherSessionsRequest>))]
[JsonSerializable(typeof(BaseApiResponse<TerminateSessionsResponse>))]
[JsonSerializable(typeof(BaseApiRequest<UpdateSessionInactivityRequest>))]
[JsonSerializable(typeof(BaseApiResponse<UpdateSessionInactivityResponse>))]
[JsonSerializable(typeof(BaseApiRequest<ConfirmSessionRequest>))]
[JsonSerializable(typeof(BaseApiResponse<ConfirmSessionResponse>))]
[JsonSerializable(typeof(BaseApiRequest<MusicFeaturesRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicFeaturesResponse>))]
[JsonSerializable(typeof(BaseApiRequest<MusicLikeRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicLikeResponse>))]
[JsonSerializable(typeof(DateTimeOffset))]
[JsonSerializable(typeof(TimeSpan))]
[JsonSerializable(typeof(GlobalSearchItemResponse))]
[JsonSerializable(typeof(Mizon.Server.API.Hubs.MelodyPitchBatch))]
[JsonSerializable(typeof(Mizon.Server.Logic.Operations.Musics.Recognition.AcousticFingerprintBatch))]
[JsonSerializable(typeof(Mizon.Server.Logic.Operations.Musics.Recognition.AcousticRecognitionResult))]
[JsonSerializable(typeof(MusicListenerPresenceResponse))]
[JsonSerializable(typeof(ClientWindowPresenceResponse))]
[JsonSerializable(typeof(ClientAccountPresenceResponse))]
[JsonSerializable(typeof(OnlineClientCount))]
[JsonSerializable(typeof(List<MusicListenerPresenceResponse>))]
[JsonSerializable(typeof(BaseApiRequest<LoginRequest>))]
[JsonSerializable(typeof(BaseApiRequest<RegisterRequest>))]
[JsonSerializable(typeof(BaseApiResponse<RegisterResponse>))]
[JsonSerializable(typeof(BaseApiResponse<LoginResponse>))]
[JsonSerializable(typeof(BaseApiRequest<MeRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MeResponse>))]
[JsonSerializable(typeof(BaseApiRequest<ClientProfileRequest>))]
[JsonSerializable(typeof(BaseApiResponse<ClientProfileResponse>))]
[JsonSerializable(typeof(BaseApiRequest<FollowingActivitiesRequest>))]
[JsonSerializable(typeof(BaseApiResponse<FollowingActivitiesResponse>))]
[JsonSerializable(typeof(BaseApiRequest<MusicPlayRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicPlayResponse>))]

[JsonSerializable(typeof(BaseApiRequest<LogoutRequest>))]
[JsonSerializable(typeof(BaseApiResponse<LogoutResponse>))]

[JsonSerializable(typeof(BaseApiRequest<MusicRequest>))]
[JsonSerializable(typeof(BaseApiRequest<MusicSuggestionRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicSuggestionResponse>))]
[JsonSerializable(typeof(BaseApiResponse<MusicResponse>))]


[JsonSerializable(typeof(BaseApiRequest<MusicFileWaveformRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicFileWaveformResponse>))]
[JsonSerializable(typeof(BaseApiRequest<MusicFileStructuresRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicFileStructuresResponse>))]

[JsonSerializable(typeof(BaseApiRequest<MusicFileRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicFileResponse>))]

[JsonSerializable(typeof(BaseApiRequest<MusicStemMixRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicStemMixResponse>))]

[JsonSerializable(typeof(BaseApiRequest<MusicLyricRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicLyricResponse>))]

[JsonSerializable(typeof(BaseApiRequest<MusicLyricLineRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicLyricLineResponse>))]

[JsonSerializable(typeof(BaseApiRequest<MusicReactionRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicReactionResponse>))]
[JsonSerializable(typeof(BaseApiRequest<MusicPlaylistsRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicPlaylistsResponse>))]
[JsonSerializable(typeof(BaseApiRequest<MusicLibraryRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicLibraryResponse>))]
[JsonSerializable(typeof(BaseApiRequest<MusicPlaylistDetailsRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicPlaylistDetailsResponse>))]
[JsonSerializable(typeof(BaseApiRequest<MusicPlaylistMembershipRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicPlaylistMembershipResponse>))]
[JsonSerializable(typeof(BaseApiRequest<MusicPlaylistCreateRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicPlaylistCreateResponse>))]
[JsonSerializable(typeof(BaseApiRequest<MusicViewRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicViewResponse>))]
[JsonSerializable(typeof(BaseApiRequest<MusicViewTrendRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicViewTrendResponse>))]
[JsonSerializable(typeof(BaseApiRequest<MusicInsightRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicViewHistoryResponse>))]
[JsonSerializable(typeof(BaseApiResponse<MusicCommentInsightsResponse>))]
[JsonSerializable(typeof(BaseApiResponse<MusicListeningInsightsResponse>))]
[JsonSerializable(typeof(BaseApiResponse<MusicPlaylistInsightsResponse>))]
[JsonSerializable(typeof(BaseApiResponse<MusicVoiceVariantsResponse>))]
[JsonSerializable(typeof(BaseApiResponse<MusicPulseInsightsResponse>))]

[JsonSerializable(typeof(BaseApiRequest<MusicReactionsRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicReactionsResponse>))]
[JsonSerializable(typeof(BaseApiRequest<MusicCommentsRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicCommentsResponse>))]
[JsonSerializable(typeof(BaseApiRequest<MusicCommentCreateRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicCommentCreateResponse>))]
[JsonSerializable(typeof(BaseApiRequest<MusicCommentVoteRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicCommentVoteResponse>))]
[JsonSerializable(typeof(BaseApiResponse<MusicCommentTagSearchResponse>))]

[JsonSerializable(typeof(BaseApiRequest<MusicReactionTypesRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicReactionTypesResponse>))]

[JsonSerializable(typeof(BaseApiRequest<MusicGenreTypesRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicGenreTypesResponse>))]

[JsonSerializable(typeof(BaseApiRequest<MusicAlbumDetailsRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicAlbumDetailsResponse>))]
[JsonSerializable(typeof(BaseApiRequest<MusicAlbumMusicsRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicTabMusicsResponse>))]
[JsonSerializable(typeof(BaseApiRequest<MusicContributorMusicsRequest>))]

[JsonSerializable(typeof(BaseApiRequest<MusicContributorRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MusicContributorsResponse>))]

[JsonSerializable(typeof(BaseApiRequest<MediaRequest>))]
[JsonSerializable(typeof(BaseApiResponse<MediaResponse>))]
[JsonSerializable(typeof(BaseApiResponse<PeerMediaManifestResponse>))]

[JsonSerializable(typeof(BaseApiRequest<StoryRequest>))]
[JsonSerializable(typeof(BaseApiRequest<StoriesRequest>))]
[JsonSerializable(typeof(BaseApiRequest<MusicStoriesRequest>))]
[JsonSerializable(typeof(BaseApiResponse<StoryResponse>))]
[JsonSerializable(typeof(BaseApiRequest<StoryLikeRequest>))]
[JsonSerializable(typeof(BaseApiRequest<StoryCreateRequest>))]
[JsonSerializable(typeof(BaseApiResponse<StoriesResponse>))]


internal partial class MizonJsonContexts : JsonSerializerContext
{
}
