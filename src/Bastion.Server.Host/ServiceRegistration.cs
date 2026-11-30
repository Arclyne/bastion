using System;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Chat;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Moderation;
using Bastion.Server.Application.PlayedMatches;
using Bastion.Server.Application.PrivateChat;
using Bastion.Server.Application.Profiles;
using Bastion.Server.Application.Ranking;
using Bastion.Server.Application.Registrations;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Accounts;
using Bastion.Server.Host.Chat;
using Bastion.Server.Host.Friends;
using Bastion.Server.Host.Leaderboards;
using Bastion.Server.Host.Matches;
using Bastion.Server.Host.MatchHistory;
using Bastion.Server.Host.Matchmaking;
using Bastion.Server.Host.PrivateChat;
using Bastion.Server.Host.Profiles;
using Bastion.Server.Host.Registrations;
using Bastion.Server.Host.Reports;
using Bastion.Server.Host.Rooms;
using Bastion.Server.Host.Sessions;
using CoreWCF.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Bastion.Server.Host;

public static class ServiceRegistration
{
    public static IServiceCollection AddBastionApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<ITwoFactorVerifier, TwoFactorVerifier>();
        services.AddScoped<AccountSecurity>();
        services.AddScoped<ILoginService, LoginService>();
        services.AddScoped<IGuestEntryService, GuestEntryService>();
        services.AddScoped<ITwoFactorSettingsService, TwoFactorSettingsService>();
        services.AddScoped<IPasswordChangeService, PasswordChangeService>();
        services.AddScoped<ILogoutService, LogoutService>();
        services.AddScoped<IProfileEditService, ProfileEditService>();
        services.AddScoped<IPlayerReportService, PlayerReportService>();
        services.AddScoped<IProfilePhotoService, ProfilePhotoService>();
        services.AddScoped<IProfileQueryService, ProfileQueryService>();
        services.AddScoped<IPlayedMatchService, PlayedMatchService>();
        services.AddScoped<ISessionVerifier, SessionVerifier>();
        services.AddScoped<ILobbyChatService, LobbyChatService>();
        services.AddScoped<IMatchChatService, MatchChatService>();
        services.AddScoped<MatchAbandonmentFollowUp>();
        services.AddScoped<IMatchAbandonmentService, MatchAbandonmentService>();
        services.AddScoped<IMatchMoveService, MatchMoveService>();
        services.AddScoped<IMatchCloser, MatchCloser>();
        services.AddScoped<MatchMoveFollowUp>();
        services.AddScoped<IMatchClockService, MatchClockService>();
        services.AddScoped<IMatchClosureRetryService, MatchClosureRetryService>();
        services.AddScoped<IMatchConnectionService, MatchConnectionService>();
        services.AddScoped<IMatchRecoveryService, MatchRecoveryService>();
        services.AddScoped<MatchConnectionFollowUp>();
        services.AddScoped<IMatchDrawService, MatchDrawService>();
        services.AddScoped<MatchDrawFollowUp>();
        services.AddScoped<IChatModerator, ChatModerator>();
        services.AddScoped<IMatchSearchService, MatchSearchService>();
        services.AddScoped<IMatchmakingPlayerVerifier, MatchmakingPlayerVerifier>();
        services.AddScoped<IFriendListService, FriendListService>();
        services.AddScoped<IFriendRequestService, FriendRequestService>();
        services.AddScoped<IFriendPresenceService, FriendPresenceService>();
        services.AddScoped<PrivateChatChannel>();
        services.AddScoped<IPrivateChatService, PrivateChatService>();
        services.AddScoped<IPrivateRoomService, PrivateRoomService>();
        services.AddScoped<IRoomPlayerVerifier, RoomPlayerVerifier>();
        services.AddScoped<IRoomSettingsValidator, RoomSettingsValidator>();
        services.AddScoped<IRoomMatchService, RoomMatchService>();
        services.AddScoped<IFriendInvitationService, FriendInvitationService>();
        services.AddScoped<RoomInvitationDesk>();
        services.AddScoped<IRankingService, RankingService>();
        services.AddScoped<IAccountRegistrationService, AccountRegistrationService>();
        services.AddSingleton<IMatchmakingQueue, MatchmakingQueue>();
        services.AddSingleton<IRoomRegistry, RoomRegistry>();
        services.AddSingleton<IRoomKeeper, RoomKeeper>();
        services.AddSingleton<IRoomMatchStarter, RoomMatchStarter>();
        services.AddSingleton<IPrivateMatchCreator, PrivateMatchCreator>();
        services.AddSingleton<IPlayerActivity, PlayerActivity>();
        services.AddSingleton<IRankedMatchCreator, RankedMatchCreator>();
        services.AddSingleton<ILobbyChatRoom, LobbyChatRoom>();
        services.AddSingleton<IMatchChatRelay, MatchChatRelay>();
        services.AddSingleton<IPrivateChatRoom, PrivateChatRoom>();
        services.AddSingleton<IMatchmakingDispatcher, MatchmakingDispatcher>();
        services.AddSingleton<IMatchGate, MatchGate>();
        services.AddSingleton<IMatchClosureStore, MatchClosureStore>();
        services.AddSingleton<RegistrationGenerators>();
        return services;
    }

    public static IServiceCollection AddBastionHost(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton(TimeProvider.System);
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
        services.AddSingleton<SanctionFollowUp>();
        services.AddHostedService<MatchmakingBackgroundService>();
        services.AddHostedService<MatchConnectionWatcher>();
        services.AddHostedService<MatchClockBackgroundService>();
        services.AddHostedService<MatchClosureRetryBackgroundService>();
        services.AddHostedService<RoomCleanupService>();
        services.AddHostedService<RoomInvitationExpiryService>();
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

        serviceBuilder.AddService<AccountService>();
        serviceBuilder.AddService<TwoFactorService>();
        serviceBuilder.AddService<AccountSettingsService>();
        serviceBuilder.AddService<ProfileService>();
        serviceBuilder.AddService<MatchHistoryService>();
        serviceBuilder.AddService<ReportService>();
        serviceBuilder.AddService<SessionService>();
        serviceBuilder.AddService<ChatService>();
        serviceBuilder.AddService<MatchmakingService>();
        serviceBuilder.AddService<MatchService>();
        serviceBuilder.AddService<FriendshipService>();
        serviceBuilder.AddService<ConversationService>();
        serviceBuilder.AddService<RoomService>();
        serviceBuilder.AddService<RoomInvitationService>();
        serviceBuilder.AddService<LeaderboardService>();
        serviceBuilder.AddService<RegistrationService>();
        return serviceBuilder;
    }

    private static NotificationChannelRegistry GetChannelRegistry(IServiceProvider provider)
    {
        return provider.GetRequiredService<NotificationChannelRegistry>();
    }
}
