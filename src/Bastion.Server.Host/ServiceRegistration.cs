using System;
using System.Threading.Tasks;
using Bastion.Contracts;
using Bastion.Contracts.Accounts.Login;
using Bastion.Contracts.Accounts.Settings;
using Bastion.Contracts.Accounts.TwoFactor;
using Bastion.Contracts.Chat;
using Bastion.Contracts.Friends;
using Bastion.Contracts.Leaderboards;
using Bastion.Contracts.MatchHistory;
using Bastion.Contracts.Matches;
using Bastion.Contracts.Matchmaking;
using Bastion.Contracts.PrivateChat;
using Bastion.Contracts.Profiles;
using Bastion.Contracts.Registrations;
using Bastion.Contracts.Reports;
using Bastion.Contracts.Rooms;
using Bastion.Contracts.Sessions;
using Bastion.Server.Application.Accounts.Guests;
using Bastion.Server.Application.Accounts.Login;
using Bastion.Server.Application.Accounts.Languages;
using Bastion.Server.Application.Accounts.Passwords;
using Bastion.Server.Application.Accounts.TwoFactor;
using Bastion.Server.Application.Chat;
using Bastion.Server.Application.Chat.LobbyChat;
using Bastion.Server.Application.Chat.MatchChat;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.Friends.Presence;
using Bastion.Server.Application.Friends.Requests;
using Bastion.Server.Application.Friends.Roster;
using Bastion.Server.Application.Mail;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Abandonment;
using Bastion.Server.Application.Matches.Clock;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Matches.Connection;
using Bastion.Server.Application.Matches.Draws;
using Bastion.Server.Application.Matches.Moves;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Matchmaking.Creation;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Application.Matchmaking.Search;
using Bastion.Server.Application.Moderation;
using Bastion.Server.Application.PlayedMatches;
using Bastion.Server.Application.PrivateChat;
using Bastion.Server.Application.Profiles;
using Bastion.Server.Application.Ranking;
using Bastion.Server.Application.Registrations;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Rooms.Invitations;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Accounts;
using Bastion.Server.Host.Chat;
using Bastion.Server.Host.Common;
using Bastion.Server.Host.Friends;
using Bastion.Server.Host.Leaderboards;
using Bastion.Server.Host.MatchHistory;
using Bastion.Server.Host.Matches;
using Bastion.Server.Host.Matchmaking;
using Bastion.Server.Host.PrivateChat;
using Bastion.Server.Host.Profiles;
using Bastion.Server.Host.Registrations;
using Bastion.Server.Host.Reports;
using Bastion.Server.Host.Rooms;
using Bastion.Server.Host.Sessions;
using CoreWCF;
using CoreWCF.Configuration;
using CoreWCF.Description;
using Microsoft.Extensions.DependencyInjection;

namespace Bastion.Server.Host;

public static class ServiceRegistration
{
    private const string EndpointAddressRoot = "/";

    public static IServiceCollection AddBastionApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<IConcurrentChangeRetry, ConcurrentChangeRetry>();
        services.AddScoped<IPasswordVerifier, PasswordVerifier>();
        services.AddScoped<ITwoFactorVerifier, TwoFactorVerifier>();
        services.AddScoped<ILoginService, LoginService>();
        services.AddScoped<IGuestEntryService, GuestEntryService>();
        services.AddScoped<IAccountNoticeSender, AccountNoticeSender>();
        services.AddScoped<ITwoFactorSettingsService, TwoFactorSettingsService>();
        services.AddScoped<IPasswordChangeService, PasswordChangeService>();
        services.AddScoped<IPreferredLanguageService, PreferredLanguageService>();
        services.AddScoped<ILogoutService, LogoutService>();
        services.AddScoped<IProfileEditService, ProfileEditService>();
        services.AddScoped<IPlayerReportService, PlayerReportService>();
        services.AddScoped<IProfilePhotoService, ProfilePhotoService>();
        services.AddScoped<IProfileQueryService, ProfileQueryService>();
        services.AddScoped<IPlayedMatchService, PlayedMatchService>();
        services.AddScoped<ISessionVerifier, SessionVerifier>();
        services.AddScoped<ISessionExpiryService, SessionExpiryService>();
        services.AddScoped<ILobbyChatService, LobbyChatService>();
        services.AddScoped<IMatchChatService, MatchChatService>();
        services.AddScoped<IMatchAbandonmentService, MatchAbandonmentService>();
        services.AddScoped<IMatchMoveService, MatchMoveService>();
        services.AddScoped<IMatchCloser, MatchCloser>();
        services.AddScoped<IMatchClockService, MatchClockService>();
        services.AddScoped<IMatchClosureRetryService, MatchClosureRetryService>();
        services.AddScoped<IMatchConnectionService, MatchConnectionService>();
        services.AddScoped<IMatchDrawService, MatchDrawService>();
        services.AddScoped<IChatModerator, ChatModerator>();
        services.AddScoped<IMatchSearchService, MatchSearchService>();
        services.AddScoped<IMatchmakingPlayerVerifier, MatchmakingPlayerVerifier>();
        services.AddScoped<IFriendListService, FriendListService>();
        services.AddScoped<IFriendRequestService, FriendRequestService>();
        services.AddScoped<IFriendPresenceService, FriendPresenceService>();
        services.AddScoped<IPrivateChatService, PrivateChatService>();
        services.AddScoped<IPrivateRoomService, PrivateRoomService>();
        services.AddScoped<IRoomPlayerVerifier, RoomPlayerVerifier>();
        services.AddScoped<IRoomSettingsValidator, RoomSettingsValidator>();
        services.AddScoped<IFriendInvitationService, FriendInvitationService>();
        services.AddScoped<IRankingService, RankingService>();
        services.AddScoped<IAccountRegistrationService, AccountRegistrationService>();
        services.AddSingleton<IMatchmakingPool, MatchmakingPool>();
        services.AddSingleton<IRoomRegistry, RoomRegistry>();
        services.AddSingleton<IRoomKeeper, RoomKeeper>();
        services.AddSingleton<IPrivateMatchCreator, PrivateMatchCreator>();
        services.AddSingleton<IRankedMatchCreator, RankedMatchCreator>();
        services.AddSingleton<ILobbyChatRoom, LobbyChatRoom>();
        services.AddSingleton<IChatRateLimiter, ChatRateLimiter>();
        services.AddSingleton<IMatchmakingDispatcher, MatchmakingDispatcher>();
        services.AddSingleton<IMatchGate, MatchGate>();
        services.AddSingleton<IMatchClosureStore, MatchClosureStore>();
        services.AddSingleton<IMatchReviewLog, MatchReviewLog>();
        return services;
    }

    public static IServiceCollection AddBastionHost(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(TaskScheduler.Default);
        services.AddSingleton<IServiceBehavior, ServiceFailureHandler>();
        services.AddSingleton<IFriendPresenceReporter, FriendPresenceReporter>();
        services.AddSingleton<NotificationChannelRegistry>();
        services.AddSingleton<INotificationChannelRegistry>(GetChannelRegistry);
        services.AddSingleton<IChatBroadcaster>(GetChannelRegistry);
        services.AddSingleton<IMatchChatNotifier>(GetChannelRegistry);
        services.AddSingleton<IMatchmakingNotifier>(GetChannelRegistry);
        services.AddSingleton<IMatchEndNotifier>(GetChannelRegistry);
        services.AddSingleton<IMatchMoveNotifier>(GetChannelRegistry);
        services.AddSingleton<IMatchConnectionNotifier>(GetChannelRegistry);
        services.AddSingleton<IMatchDrawNotifier>(GetChannelRegistry);
        services.AddSingleton<IPlayerPresence>(GetChannelRegistry);
        services.AddSingleton<IFriendNotifier>(GetChannelRegistry);
        services.AddSingleton<IPrivateMessageNotifier>(GetChannelRegistry);
        services.AddSingleton<IRoomNotifier>(GetChannelRegistry);
        services.AddSingleton<ISanctionNotifier>(GetChannelRegistry);
        services.AddSingleton<ISessionChannelCloser>(GetChannelRegistry);
        services.AddSingleton<IPlayingDevice>(GetChannelRegistry);
        services.AddScoped<IPlayerConnector, PlayerConnector>();
        services.AddHostedService<MatchmakingBackgroundService>();
        services.AddHostedService<MatchConnectionWatcher>();
        services.AddHostedService<MatchClockBackgroundService>();
        services.AddHostedService<MatchClosureRetryBackgroundService>();
        services.AddHostedService<RoomCleanupService>();
        services.AddHostedService<RoomInvitationExpiryService>();
        services.AddHostedService<RoomAbsenceReviewService>();
        services.AddHostedService<RoomIdlenessReviewService>();
        services.AddHostedService<SessionExpiryBackgroundService>();
        services.AddTransient<AccountService>();
        services.AddTransient<TwoFactorService>();
        services.AddTransient<AccountSettingsService>();
        services.AddTransient<ProfileService>();
        services.AddTransient<MatchHistoryService>();
        services.AddTransient<ReportService>();
        services.AddTransient<SessionService>();
        services.AddTransient<ChatService>();
        services.AddTransient<MatchmakingService>();
        services.AddTransient<MatchService>();
        services.AddTransient<FriendshipService>();
        services.AddTransient<ConversationService>();
        services.AddTransient<RoomService>();
        services.AddTransient<RoomInvitationService>();
        services.AddTransient<LeaderboardService>();
        services.AddTransient<RegistrationService>();
        return services;
    }

    public static IServiceBuilder AddBastionServices(this IServiceBuilder serviceBuilder)
    {
        ArgumentNullException.ThrowIfNull(serviceBuilder);

        NetTcpBinding standardBinding = ServiceBindings.CreateStandardBinding();
        NetTcpBinding largeMessageBinding = ServiceBindings.CreateLargeMessageBinding();
        NetTcpBinding notificationBinding = ServiceBindings.CreateNotificationBinding();
        serviceBuilder.AddService<AccountService>();
        serviceBuilder.AddServiceEndpoint<AccountService, IAccountService>(standardBinding, ToEndpointAddress(EndpointCatalog.AccountsPath));
        serviceBuilder.AddService<TwoFactorService>();
        serviceBuilder.AddServiceEndpoint<TwoFactorService, ITwoFactorService>(standardBinding, ToEndpointAddress(EndpointCatalog.TwoFactorPath));
        serviceBuilder.AddService<AccountSettingsService>();
        serviceBuilder.AddServiceEndpoint<AccountSettingsService, IAccountSettingsService>(standardBinding, ToEndpointAddress(EndpointCatalog.AccountSettingsPath));
        serviceBuilder.AddService<ProfileService>();
        serviceBuilder.AddServiceEndpoint<ProfileService, IProfileService>(largeMessageBinding, ToEndpointAddress(EndpointCatalog.ProfilesPath));
        serviceBuilder.AddService<MatchHistoryService>();
        serviceBuilder.AddServiceEndpoint<MatchHistoryService, IMatchHistoryService>(standardBinding, ToEndpointAddress(EndpointCatalog.MatchHistoryPath));
        serviceBuilder.AddService<ReportService>();
        serviceBuilder.AddServiceEndpoint<ReportService, IReportService>(standardBinding, ToEndpointAddress(EndpointCatalog.ReportsPath));
        serviceBuilder.AddService<SessionService>();
        serviceBuilder.AddServiceEndpoint<SessionService, ISessionService>(notificationBinding, ToEndpointAddress(EndpointCatalog.SessionsPath));
        serviceBuilder.AddService<ChatService>();
        serviceBuilder.AddServiceEndpoint<ChatService, IChatService>(standardBinding, ToEndpointAddress(EndpointCatalog.ChatPath));
        serviceBuilder.AddService<MatchmakingService>();
        serviceBuilder.AddServiceEndpoint<MatchmakingService, IMatchmakingService>(standardBinding, ToEndpointAddress(EndpointCatalog.MatchmakingPath));
        serviceBuilder.AddService<MatchService>();
        serviceBuilder.AddServiceEndpoint<MatchService, IMatchService>(standardBinding, ToEndpointAddress(EndpointCatalog.MatchesPath));
        serviceBuilder.AddService<FriendshipService>();
        serviceBuilder.AddServiceEndpoint<FriendshipService, IFriendshipService>(standardBinding, ToEndpointAddress(EndpointCatalog.FriendsPath));
        serviceBuilder.AddService<ConversationService>();
        serviceBuilder.AddServiceEndpoint<ConversationService, IConversationService>(standardBinding, ToEndpointAddress(EndpointCatalog.ConversationsPath));
        serviceBuilder.AddService<RoomService>();
        serviceBuilder.AddServiceEndpoint<RoomService, IRoomService>(standardBinding, ToEndpointAddress(EndpointCatalog.RoomsPath));
        serviceBuilder.AddService<RoomInvitationService>();
        serviceBuilder.AddServiceEndpoint<RoomInvitationService, IRoomInvitationService>(standardBinding, ToEndpointAddress(EndpointCatalog.RoomInvitationsPath));
        serviceBuilder.AddService<LeaderboardService>();
        serviceBuilder.AddServiceEndpoint<LeaderboardService, ILeaderboardService>(standardBinding, ToEndpointAddress(EndpointCatalog.LeaderboardPath));
        serviceBuilder.AddService<RegistrationService>();
        serviceBuilder.AddServiceEndpoint<RegistrationService, IRegistrationService>(standardBinding, ToEndpointAddress(EndpointCatalog.RegistrationsPath));
        return serviceBuilder;
    }

    private static NotificationChannelRegistry GetChannelRegistry(IServiceProvider provider)
    {
        return provider.GetRequiredService<NotificationChannelRegistry>();
    }

    private static string ToEndpointAddress(string path)
    {
        return EndpointAddressRoot + path;
    }
}
