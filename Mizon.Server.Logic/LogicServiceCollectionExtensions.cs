using Mizon.Server.Logic.Operations.Persons;
using Mizon.Server.Logic.Requests.Persons;
using Mizon.Server.Logic.Responses.Persons;
﻿using Microsoft.Extensions.DependencyInjection;
using Mizon.Server.Logic.Operations.Medias;
using Mizon.Server.Logic.Requests.Medias;
using Mizon.Server.Logic.Responses.Medias;
using System.Diagnostics.CodeAnalysis;

namespace Mizon.Server.Logic;

public static class LogicServiceCollectionExtensions
{
    public static IServiceCollection AddMizonLogic(this IServiceCollection services)
    {
        services.AddApiOperation<LoginOperation, LoginRequest, LoginResponse>();
        services.AddApiOperation<RegisterOperation, RegisterRequest, RegisterResponse>();
        services.AddApiOperation<MeOperation, MeRequest, MeResponse>();
        services.AddApiOperation<WindowsExplorerMenuOperation, WindowsExplorerMenuRequest, WindowsExplorerMenuResponse>();
        services.AddApiOperation<ClientMoodTypesOperation, ClientMoodTypesRequest, ClientMoodTypesResponse>();
        services.AddApiOperation<ClientMoodOperation, ClientMoodRequest, ClientMoodResponse>();
        services.AddScoped<ClientMoodInitializeOperation>();
        services.AddApiOperation<ClientProfileOperation, ClientProfileRequest, ClientProfileResponse>();
        services.AddApiOperation<PersonProfileOperation, PersonProfileRequest, PersonProfileResponse>();
        services.AddApiOperation<FeaturedPersonsOperation, FeaturedPersonsRequest, FeaturedPersonsResponse>();
        services.AddApiOperation<PersonMusicsOperation, PersonMusicsRequest, PersonMusicsResponse>();
        services.AddApiOperation<PersonFollowOperation, PersonFollowRequest, PersonFollowResponse>();
        services.AddApiOperation<FollowingActivitiesOperation, FollowingActivitiesRequest, FollowingActivitiesResponse>();
        services.AddApiOperation<LogoutOperation, LogoutRequest, LogoutResponse>();
        services.AddScoped<ClientSessionMutations>();
        services.AddScoped<IClientSessionAuthorization, ClientSessionAuthorization>();
        services.AddApiOperation<ClientSessionsOperation, ClientSessionsRequest, ClientSessionsResponse>();
        services.AddApiOperation<TerminateSessionOperation, TerminateSessionRequest, TerminateSessionsResponse>();
        services.AddApiOperation<TerminateOtherSessionsOperation, TerminateOtherSessionsRequest, TerminateSessionsResponse>();
        services.AddApiOperation<UpdateSessionInactivityOperation, UpdateSessionInactivityRequest, UpdateSessionInactivityResponse>();
        services.AddApiOperation<ConfirmSessionOperation, ConfirmSessionRequest, ConfirmSessionResponse>();
        services.AddApiOperation<MusicOperation, MusicRequest, MusicResponse>();
        services.AddApiOperation<MusicSuggestionOperation, MusicSuggestionRequest, MusicSuggestionResponse>();
        services.AddApiOperation<FindClientIdOperation, FindClientIdRequest, FindClientIdResponse>();
        services.AddApiOperation<MusicFileWaveformOperation, MusicFileWaveformRequest, MusicFileWaveformResponse>();
        services.AddApiOperation<MusicFileStructuresOperation, MusicFileStructuresRequest, MusicFileStructuresResponse>();
        services.AddApiOperation<MusicFileOperation, MusicFileRequest, MusicFileResponse>();
        services.AddApiOperation<MusicStemMixOperation, MusicStemMixRequest, MusicStemMixResponse>();
        services.AddApiOperation<MusicLyricOperation, MusicLyricRequest, MusicLyricResponse>();
        services.AddApiOperation<MusicLyricLineOperation, MusicLyricLineRequest, MusicLyricLineResponse>();
        services.AddApiOperation<MusicReactionOperation, MusicReactionRequest, MusicReactionResponse>();
        services.AddApiOperation<MusicViewOperation, MusicViewRequest, MusicViewResponse>();
        services.AddApiOperation<MusicViewTrendOperation, MusicViewTrendRequest, MusicViewTrendResponse>();
        services.AddApiOperation<MusicViewHistoryOperation, MusicViewTrendRequest, MusicViewHistoryResponse>();
        services.AddApiOperation<MusicCommentInsightsOperation, MusicInsightRequest, MusicCommentInsightsResponse>();
        services.AddApiOperation<MusicListeningInsightsOperation, MusicInsightRequest, MusicListeningInsightsResponse>();
        services.AddApiOperation<MusicPlaylistInsightsOperation, MusicInsightRequest, MusicPlaylistInsightsResponse>();
        services.AddApiOperation<MusicVoiceVariantsOperation, MusicInsightRequest, MusicVoiceVariantsResponse>();
        services.AddApiOperation<MusicPulseInsightsOperation, MusicInsightRequest, MusicPulseInsightsResponse>();
        services.AddApiOperation<MusicPlayOperation, MusicPlayRequest, MusicPlayResponse>();
        services.AddApiOperation<MusicReactionsOperation, MusicReactionsRequest, MusicReactionsResponse>();
        services.AddApiOperation<MusicReactionTypesOperation, MusicReactionTypesRequest, MusicReactionTypesResponse>();
        services.AddApiOperation<MusicGenreTypesOperation, MusicGenreTypesRequest, MusicGenreTypesResponse>();
        services.AddApiOperation<MusicAlbumDetailsOperation, MusicAlbumDetailsRequest, MusicAlbumDetailsResponse>();
        services.AddApiOperation<MusicAlbumMusicsOperation, MusicAlbumMusicsRequest, MusicTabMusicsResponse>();
        services.AddApiOperation<MusicContributorMusicsOperation, MusicContributorMusicsRequest, MusicTabMusicsResponse>();
        services.AddApiOperation<MusicCommentsOperation, MusicCommentsRequest, MusicCommentsResponse>();
        services.AddApiOperation<MusicCommentCreateOperation, MusicCommentCreateRequest, MusicCommentCreateResponse>();
        services.AddApiOperation<MusicCommentVoteOperation, MusicCommentVoteRequest, MusicCommentVoteResponse>();
        services.AddApiOperation<MusicCommentTagSearchOperation, MusicCommentTagSearchRequest, MusicCommentTagSearchResponse>();
        services.AddApiOperation<MusicContributorOperation, MusicContributorRequest, MusicContributorsResponse>();
        services.AddApiOperation<MusicPlaylistsOperation, MusicPlaylistsRequest, MusicPlaylistsResponse>();
        services.AddApiOperation<MusicLibraryOperation, MusicLibraryRequest, MusicLibraryResponse>();
        services.AddApiOperation<MusicFeaturesOperation, MusicFeaturesRequest, MusicFeaturesResponse>();
        services.AddApiOperation<MusicLikeOperation, MusicLikeRequest, MusicLikeResponse>();
        services.AddApiOperation<MusicPlaylistDetailsOperation, MusicPlaylistDetailsRequest, MusicPlaylistDetailsResponse>();
        services.AddApiOperation<MusicPlaylistMembershipOperation, MusicPlaylistMembershipRequest, MusicPlaylistMembershipResponse>();
        services.AddApiOperation<MusicPlaylistCreateOperation, MusicPlaylistCreateRequest, MusicPlaylistCreateResponse>();
        services.AddApiOperation<MediaOperation, MediaRequest, MediaResponse>();
        services.AddApiOperation<StoriesOperation, StoriesRequest, StoriesResponse>();
        services.AddApiOperation<MusicStoriesOperation, MusicStoriesRequest, StoriesResponse>();
        services.AddApiOperation<StoryDetailsOperation, StoryRequest, StoryResponse>();
        services.AddApiOperation<StoryViewOperation, StoryRequest, StoryResponse>();
        services.AddApiOperation<StoryLikeOperation, StoryLikeRequest, StoryResponse>();
        services.AddApiOperation<StoryCreateOperation, StoryCreateRequest, StoryResponse>();
        services.AddScoped<GlobalSearchOperation>();



        return services;
    }


    public static IServiceCollection AddApiOperation<
       [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)]
    TOperation,
       TRequest,
       TResponse>(this IServiceCollection services)
       where TOperation : class, IApiOperation<TRequest, TResponse>
       where TRequest : IApiRequest
       where TResponse : IApiResponse
    {
        services.AddScoped<TOperation>();
        return services;
    }
}
