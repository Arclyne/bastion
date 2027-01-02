using System;
using System.ServiceModel;
using Bastion.Client.Networking.Accounts.Login;
using Bastion.Client.Networking.Accounts.Settings;
using Bastion.Client.Networking.Accounts.TwoFactor;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Chat;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.MatchHistory;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.PrivateChat;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Ranking;
using Bastion.Client.Networking.Registrations;
using Bastion.Client.Networking.Reports;
using Bastion.Client.Networking.Rooms;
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

namespace Bastion.Client.Networking;

public sealed class ServerConnection : IDisposable
{
    private readonly ServiceChannel<IAccountService> _accountChannel;
    private readonly ServiceChannel<ITwoFactorService> _twoFactorChannel;
    private readonly ServiceChannel<IAccountSettingsService> _accountSettingsChannel;
    private readonly ServiceChannel<IProfileService> _profileChannel;
    private readonly ServiceChannel<IMatchHistoryService> _matchHistoryChannel;
    private readonly ServiceChannel<IChatService> _chatChannel;
    private readonly ServiceChannel<IMatchmakingService> _matchmakingChannel;
    private readonly ServiceChannel<IMatchService> _matchChannel;
    private readonly ServiceChannel<IFriendshipService> _friendshipChannel;
    private readonly ServiceChannel<IConversationService> _conversationChannel;
    private readonly ServiceChannel<IRoomService> _roomChannel;
    private readonly ServiceChannel<IRoomInvitationService> _roomInvitationChannel;
    private readonly ServiceChannel<ILeaderboardService> _leaderboardChannel;
    private readonly ServiceChannel<IRegistrationService> _registrationChannel;
    private readonly ServiceChannel<IReportService> _reportChannel;
    private readonly SessionChannelFactory _sessionChannelFactory;
    private readonly NotificationClient _notifications;

    public ServerConnection(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        _accountChannel = new ServiceChannel<IAccountService>(EndpointCatalog.AccountsPath);
        _twoFactorChannel = new ServiceChannel<ITwoFactorService>(EndpointCatalog.TwoFactorPath);
        _accountSettingsChannel = new ServiceChannel<IAccountSettingsService>(EndpointCatalog.AccountSettingsPath);
        NetTcpBinding largeMessageBinding = ChannelLifecycle.CreateLargeMessageBinding();
        _profileChannel = new ServiceChannel<IProfileService>(EndpointCatalog.ProfilesPath, largeMessageBinding);
        _matchHistoryChannel = new ServiceChannel<IMatchHistoryService>(EndpointCatalog.MatchHistoryPath);
        _chatChannel = new ServiceChannel<IChatService>(EndpointCatalog.ChatPath);
        _matchmakingChannel = new ServiceChannel<IMatchmakingService>(EndpointCatalog.MatchmakingPath);
        _matchChannel = new ServiceChannel<IMatchService>(EndpointCatalog.MatchesPath);
        _friendshipChannel = new ServiceChannel<IFriendshipService>(EndpointCatalog.FriendsPath);
        _conversationChannel = new ServiceChannel<IConversationService>(EndpointCatalog.ConversationsPath);
        _roomChannel = new ServiceChannel<IRoomService>(EndpointCatalog.RoomsPath);
        _roomInvitationChannel = new ServiceChannel<IRoomInvitationService>(EndpointCatalog.RoomInvitationsPath);
        _leaderboardChannel = new ServiceChannel<ILeaderboardService>(EndpointCatalog.LeaderboardPath);
        _registrationChannel = new ServiceChannel<IRegistrationService>(EndpointCatalog.RegistrationsPath);
        _reportChannel = new ServiceChannel<IReportService>(EndpointCatalog.ReportsPath);
        var notificationCallback = new NotificationCallback();
        _sessionChannelFactory = new SessionChannelFactory(notificationCallback);
        _notifications = new NotificationClient(notificationCallback, _sessionChannelFactory, timeProvider);
        Accounts = new AccountClient(_accountChannel);
        TwoFactor = new TwoFactorClient(Watch(_twoFactorChannel));
        AccountSettings = new AccountSettingsClient(Watch(_accountSettingsChannel));
        Profiles = new ProfileClient(Watch(_profileChannel));
        MatchHistory = new MatchHistoryClient(Watch(_matchHistoryChannel));
        Notifications = _notifications;
        Chat = new ChatClient(Watch(_chatChannel), _notifications);
        Matchmaking = new MatchmakingClient(Watch(_matchmakingChannel), _notifications);
        Matches = new MatchClient(Watch(_matchChannel), _notifications);
        Friends = new FriendClient(Watch(_friendshipChannel));
        Conversations = new ConversationClient(Watch(_conversationChannel));
        Rooms = new RoomClient(Watch(_roomChannel), _notifications);
        RoomInvitations = new RoomInvitationClient(Watch(_roomInvitationChannel), _notifications);
        Leaderboard = new LeaderboardClient(Watch(_leaderboardChannel));
        Registrations = new RegistrationClient(_registrationChannel);
        Reports = new ReportClient(Watch(_reportChannel));
    }

    public IAccountClient Accounts { get; }

    public ITwoFactorClient TwoFactor { get; }

    public IAccountSettingsClient AccountSettings { get; }

    public IProfileClient Profiles { get; }

    public IMatchHistoryClient MatchHistory { get; }

    public INotificationClient Notifications { get; }

    public IChatClient Chat { get; }

    public IMatchmakingClient Matchmaking { get; }

    public IMatchClient Matches { get; }

    public IFriendClient Friends { get; }

    public IConversationClient Conversations { get; }

    public IRoomClient Rooms { get; }

    public IRoomInvitationClient RoomInvitations { get; }

    public ILeaderboardClient Leaderboard { get; }

    public IRegistrationClient Registrations { get; }

    public IReportClient Reports { get; }

    public void Dispose()
    {
        _notifications.Dispose();
        _sessionChannelFactory.Dispose();
        _chatChannel.Dispose();
        _matchmakingChannel.Dispose();
        _matchChannel.Dispose();
        _friendshipChannel.Dispose();
        _conversationChannel.Dispose();
        _roomChannel.Dispose();
        _roomInvitationChannel.Dispose();
        _twoFactorChannel.Dispose();
        _accountSettingsChannel.Dispose();
        _profileChannel.Dispose();
        _matchHistoryChannel.Dispose();
        _leaderboardChannel.Dispose();
        _registrationChannel.Dispose();
        _reportChannel.Dispose();
        _accountChannel.Dispose();
    }

    private WatchedServiceChannel<TContract> Watch<TContract>(ServiceChannel<TContract> serviceChannel)
        where TContract : class
    {
        return new WatchedServiceChannel<TContract>(serviceChannel, _notifications);
    }
}
