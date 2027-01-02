using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Contracts.Friends;
using Bastion.Contracts.Notifications;
using Bastion.Contracts.Notifications.Chat;
using Bastion.Contracts.Notifications.Friends;
using Bastion.Contracts.Notifications.Matches;
using Bastion.Contracts.Notifications.Matchmaking;
using Bastion.Contracts.Notifications.Rooms;
using Bastion.Domain.Chat;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Walls;
using Bastion.Domain.Moderation;
using Bastion.Domain.Profiles;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Chat;
using Bastion.Server.Application.Friends.Presence;
using Bastion.Server.Application.Friends.Requests;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Matches.Connection;
using Bastion.Server.Application.Matches.Moves;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Matchmaking.Creation;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Application.PrivateChat;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Rooms.Invitations;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Friends;
using Bastion.Server.Host.Sessions;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using NSubstitute;
using Xunit;
using ChatSummary = (long MessageId, string? SenderNickname, string? Text, System.DateTime OccurredAt);
using ClosedRoomSummary = (string? Code, Bastion.Contracts.Notifications.Rooms.RoomClosedReason Reason, System.DateTime OccurredAt);
using ContractInvitationEndReason = Bastion.Contracts.Notifications.Rooms.RoomInvitationEndReason;
using ContractWallOrientation = Bastion.Contracts.Matches.WallOrientation;
using DisconnectionSummary = (object? Sender, int AccountId, bool HasOtherDevices);
using InvitationEndReason = Bastion.Server.Application.Rooms.Invitations.RoomInvitationEndReason;
using InvitationSummary = (string? HostNickname, byte? WallsPerPlayer, int RemainingSeconds, System.DateTime OccurredAt);
using MatchChatSummary = (int MatchId, long MessageId, string? SenderNickname, string? Text, System.DateTime OccurredAt);
using MatchFormatSummary = (int MatchId, byte BoardSize, byte WallsPerPlayer, byte ClockMinutes, System.DateTime OccurredAt);
using NextTurnSummary = (byte NextTurnOrder, short NextMoveNumber, int? RemainingClockMilliseconds, System.DateTime OccurredAt);
using ParticipantSummary = (string? Nickname, short? EloRating, byte TurnOrder);
using PawnMoveSummary = (int MatchId, string? MoverNickname, string? FromSquare, string? ToSquare);
using PresenceSummary = (string? FriendNickname, string? FriendCode, System.DateTime? LastSeenAt, System.DateTime OccurredAt);
using PrivateMessageSummary = (long MessageId, string? SenderNickname, string? SenderFriendCode, string? Text, System.DateTime OccurredAt);
using WallSummary = (int MatchId, string? PlacerNickname, string? Groove, byte RemainingWalls);

namespace Bastion.Server.Host.Tests.Sessions;

public sealed class TestNotificationChannelRegistry
{
    private const int PlayerAccountId = 4;
    private const int FriendAccountId = 5;
    private const int MissingAccountId = 9;
    private const int PlayerSessionId = 77;
    private const int FriendSessionId = 78;
    private const int SecondDeviceSessionId = 79;
    private const int FriendIdleSessionId = 81;
    private const int MissingSessionId = 80;
    private const string PlayerNickname = "marta_muros";
    private const string FriendNickname = "pedro_paredes";
    private const byte FriendIconId = 14;
    private const string FriendPhotoId = "friend-photo";
    private const string PlayerFriendCode = "MARTA-4821";
    private const string FriendFriendCode = "PEDRO-1937";
    private const int MatchId = 1076;
    private const long MessageId = 5310;
    private const string MessageText = "buena partida";
    private const byte FirstTurnOrder = 1;
    private const byte SecondTurnOrder = 2;
    private const short PlayerElo = 1012;
    private const byte MatchClockMinutes = 10;
    private const short NextMoveNumber = 4;
    private const int RemainingClockMilliseconds = 45000;
    private const string FromSquare = "e1";
    private const string ToSquare = "e2";
    private const string Groove = "d5";
    private const byte RemainingWalls = 7;
    private const int PlayedSeconds = 40;
    private const int MoveCount = 3;
    private const int ActivePlayerCount = 1;
    private const int RoomId = 31;
    private const string RoomCode = "K7Q2MX";
    private const byte RoomWalls = 5;
    private const byte RoomClockMinutes = 10;
    private const int InvitationSeconds = 30;
    private const int SecondsSinceSent = 3;
    private const int SecondsSinceDisconnection = 12;
    private const int DeadlineSeconds = 20;
    private const int RequestDays = 7;
    private const int HoursSinceLastSeen = 2;
    private const int SanctionDays = 3;
    private const int NoListeners = 0;
    private const int OneListener = 1;
    private const int TwoListeners = 2;
    private const int NoNotifications = 0;
    private const int OneNotification = 1;
    private const string ChannelName = "notification-channel";
    private const SearchEndReason UnknownSearchEndReason = (SearchEndReason)99;
    private const FriendPresence UnknownPresence = (FriendPresence)99;
    private const WallOrientation UnknownOrientation = (WallOrientation)99;
    private const InvitationEndReason UnknownInvitationEndReason = (InvitationEndReason)99;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _sentAt = _now.AddSeconds(-SecondsSinceSent);
    private static readonly DateTime _disconnectedAt = _now.AddSeconds(-SecondsSinceDisconnection);
    private static readonly DateTime _deadline = _now.AddSeconds(DeadlineSeconds);
    private static readonly DateTime _requestExpiresAt = _now.AddDays(RequestDays);
    private static readonly DateTime _lastSeenAt = _now.AddHours(-HoursSinceLastSeen);
    private static readonly DateTime _sanctionEndsAt = _now.AddDays(SanctionDays);
    private static readonly DateTime _invitationExpiresAt = _now.AddSeconds(InvitationSeconds);
    private static readonly int[] _playerOnly = [PlayerAccountId];
    private static readonly int[] _playerSessionOnly = [PlayerSessionId];
    private static readonly int[] _secondDeviceSessionOnly = [SecondDeviceSessionId];
    private static readonly int[] _missingSessionOnly = [MissingSessionId];
    private static readonly PlayerSession _playerSession = new(PlayerSessionId, PlayerAccountId);
    private static readonly PlayerSession _secondDeviceSession = new(SecondDeviceSessionId, PlayerAccountId);
    private static readonly PlayerSession _friendSession = new(FriendSessionId, FriendAccountId);
    private static readonly Type[] _personalNotificationTypes =
    [
        typeof(ChatMessageNotification),
        typeof(FriendRequestNotification),
        typeof(FriendshipStartedNotification),
        typeof(FriendPresenceNotification),
        typeof(PrivateMessageNotification),
        typeof(RoomInvitationNotification),
        typeof(RoomInvitationEndedNotification),
        typeof(SanctionAppliedNotification),
    ];

    private static readonly Type[] _gameNotificationTypes =
    [
        typeof(MatchFoundNotification),
        typeof(MatchChatMessageNotification),
        typeof(ParticipationEndedNotification),
        typeof(MatchEndedNotification),
        typeof(PawnMovedNotification),
        typeof(WallPlacedNotification),
        typeof(OpponentDisconnectedNotification),
        typeof(OpponentReconnectedNotification),
        typeof(DrawOfferedNotification),
        typeof(DrawRejectedNotification),
        typeof(DrawOfferExpiredNotification),
        typeof(PresenceRequestedNotification),
        typeof(SearchEndedNotification),
        typeof(RoomUpdatedNotification),
        typeof(RoomClosedNotification),
        typeof(RoomClosedNotification),
    ];

    private static readonly PlayerSession _friendIdleSession = new(FriendIdleSessionId, FriendAccountId);
    private static readonly int[] _bothPlayers = [PlayerAccountId, FriendAccountId];
    private static readonly ParticipantSummary[] _participants =
    [
        (PlayerNickname, PlayerElo, FirstTurnOrder),
        (FriendNickname, null, SecondTurnOrder),
    ];

    private readonly IMatchmakingPool _matchmakingPool = Substitute.For<IMatchmakingPool>();
    private readonly IFriendPresenceReporter _presenceReporter = Substitute.For<IFriendPresenceReporter>();
    private readonly FakeNotificationCallback _playerCallback = new();
    private readonly FakeNotificationCallback _secondDeviceCallback = new();
    private readonly FakeNotificationCallback _friendCallback = new();
    private readonly ConnectedPlayer _player = new(PlayerAccountId, PlayerNickname);
    private readonly ConnectedPlayer _friend = new(FriendAccountId, FriendNickname)
    {
        Avatar = new ProfileAvatar(FriendIconId, FriendPhotoId),
    };
    private readonly NotificationChannelRegistry _registry;
    private DisconnectionSummary _disconnection;

    public TestNotificationChannelRegistry()
    {
        var clock = new FixedTimeProvider(_now);
        var deliveryScheduler = new InlineTaskScheduler();
        _registry = new NotificationChannelRegistry(_matchmakingPool, _presenceReporter, clock, deliveryScheduler);
    }

    public static TheoryData<SearchEndReason, SearchEndedReason> SearchEndReasons => new()
    {
        { SearchEndReason.PresenceExpired, SearchEndedReason.PresenceExpired },
        { SearchEndReason.MatchCreationFailed, SearchEndedReason.MatchCreationFailed },
    };

    public static TheoryData<FriendPresence, PresenceState> Presences => new()
    {
        { FriendPresence.Connected, PresenceState.Connected },
        { FriendPresence.Disconnected, PresenceState.Disconnected },
    };

    public static TheoryData<WallOrientation, ContractWallOrientation> Orientations => new()
    {
        { WallOrientation.Horizontal, ContractWallOrientation.Horizontal },
        { WallOrientation.Vertical, ContractWallOrientation.Vertical },
    };

    public static TheoryData<InvitationEndReason, ContractInvitationEndReason> InvitationEndReasons => new()
    {
        { InvitationEndReason.Declined, ContractInvitationEndReason.Declined },
        { InvitationEndReason.Expired, ContractInvitationEndReason.Expired },
        { InvitationEndReason.Withdrawn, ContractInvitationEndReason.Withdrawn },
        { InvitationEndReason.Accepted, ContractInvitationEndReason.Accepted },
    };

    public static TheoryData<InvitationEndReason, int> HostNotificationsByEndReason => new()
    {
        { InvitationEndReason.Declined, OneNotification },
        { InvitationEndReason.Expired, OneNotification },
        { InvitationEndReason.Withdrawn, NoNotifications },
        { InvitationEndReason.Accepted, NoNotifications },
    };

    public static TheoryData<SanctionScope, SanctionAppliedScope> SanctionScopes => new()
    {
        { SanctionScope.Account, SanctionAppliedScope.Account },
        { SanctionScope.Chat, SanctionAppliedScope.Chat },
    };

    [Fact]
    public void RegisterChannel_NullSession_ThrowsArgumentNullException()
    {
        Action registerChannel = () => _registry.RegisterChannel(null!, _playerCallback);

        Assert.Throws<ArgumentNullException>("session", registerChannel);
    }

    [Fact]
    public void RegisterChannel_NullCallback_ThrowsArgumentNullException()
    {
        Action registerChannel = () => _registry.RegisterChannel(_playerSession, null!);

        Assert.Throws<ArgumentNullException>("callback", registerChannel);
    }

    [Fact]
    public void RegisterChannel_NewPlayer_KeepsPlayerChannel()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);

        Assert.True(_registry.HasNotificationChannel(PlayerAccountId));
    }

    [Fact]
    public void RegisterChannel_TwoPlayers_CountsTwoListeners()
    {
        RegisterBothPlayers();

        int listenerCount = _registry.CountListeners();

        Assert.Equal(TwoListeners, listenerCount);
    }

    [Fact]
    public void RegisterChannel_TwoDevices_CountsOneListener()
    {
        RegisterBothDevices();

        int listenerCount = _registry.CountListeners();

        Assert.Equal(OneListener, listenerCount);
    }

    [Fact]
    public void RegisterChannel_SecondDevice_SendsNoTakeover()
    {
        RegisterBothDevices();

        Assert.Empty(_playerCallback.Notifications);
    }

    [Fact]
    public void RegisterChannel_SecondDevice_KeepsPlayOnFirstDevice()
    {
        RegisterBothDevices();

        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Assert.Equal(MatchId, ReadNotification<DrawRejectedNotification>(_playerCallback).MatchId);
    }

    [Fact]
    public void RegisterChannel_SecondDeviceAlreadyClosed_KeepsPlayOnFirstDevice()
    {
        _secondDeviceCallback.State = CommunicationState.Closed;
        RegisterBothDevices();

        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Assert.Equal(MatchId, ReadNotification<DrawRejectedNotification>(_playerCallback).MatchId);
    }

    [Fact]
    public void RegisterChannel_SessionReconnects_SendsLaterNotificationsToNewChannel()
    {
        var newCallback = new FakeNotificationCallback();
        _registry.RegisterChannel(_playerSession, _playerCallback);
        _registry.RegisterChannel(_playerSession, newCallback);

        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Assert.Equal(MatchId, ReadNotification<DrawRejectedNotification>(newCallback).MatchId);
    }

    [Fact]
    public void RegisterChannel_SessionReconnects_SendsNoTakeover()
    {
        var newCallback = new FakeNotificationCallback();
        _registry.RegisterChannel(_playerSession, _playerCallback);

        _registry.RegisterChannel(_playerSession, newCallback);

        Assert.Empty(_playerCallback.Notifications);
    }

    [Fact]
    public void RegisterChannel_SearchingSessionReconnects_KeepsItsSearch()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);

        _registry.RegisterChannel(_playerSession, _secondDeviceCallback);

        _matchmakingPool.DidNotReceiveWithAnyArgs().TryRemove(default);
    }

    [Fact]
    public void IsPlaying_SessionThatReconnected_ReturnsTrue()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);
        _registry.RegisterChannel(_playerSession, _secondDeviceCallback);

        bool isPlaying = _registry.IsPlaying(_playerSession);

        Assert.True(isPlaying);
    }

    [Fact]
    public void HasPlayingDevice_PlayerConnected_ReturnsTrue()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);

        bool hasPlayingDevice = _registry.HasPlayingDevice(PlayerAccountId);

        Assert.True(hasPlayingDevice);
    }

    [Fact]
    public void HasPlayingDevice_OnlyAnIdleDeviceLeft_ReturnsFalse()
    {
        RegisterBothDevices();
        _playerCallback.RaiseClosed();

        bool hasPlayingDevice = _registry.HasPlayingDevice(PlayerAccountId);

        Assert.False(hasPlayingDevice);
    }

    [Fact]
    public void IsPlaying_OtherDeviceOfThePlayer_ReturnsFalse()
    {
        RegisterBothDevices();

        bool isPlaying = _registry.IsPlaying(_secondDeviceSession);

        Assert.False(isPlaying);
    }

    [Fact]
    public void RegisterChannel_SameChannelAgain_SendsNoTakeover()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);

        _registry.RegisterChannel(_playerSession, _playerCallback);

        Assert.Empty(_playerCallback.Notifications);
    }

    [Fact]
    public void RegisterChannel_SecondDevice_KeepsFirstSessionConnected()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);

        _registry.RegisterChannel(_secondDeviceSession, _secondDeviceCallback);

        Assert.True(_registry.IsConnected(_playerSession));
    }

    [Fact]
    public void RegisterChannel_OtherDeviceAfterLastOneClosed_PlaysThere()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);
        _playerCallback.RaiseClosed();
        _registry.RegisterChannel(_secondDeviceSession, _secondDeviceCallback);

        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Assert.Equal(MatchId, ReadNotification<DrawRejectedNotification>(_secondDeviceCallback).MatchId);
    }

    [Fact]
    public void RegisterChannel_OtherDeviceThanTheOneMovedTo_PlaysThere()
    {
        _registry.MoveTo(_playerSession);
        _registry.RegisterChannel(_secondDeviceSession, _secondDeviceCallback);

        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Assert.Equal(MatchId, ReadNotification<DrawRejectedNotification>(_secondDeviceCallback).MatchId);
    }

    [Fact]
    public void RegisterChannel_OpenChannel_ReturnsTrue()
    {
        bool isRegistered = _registry.RegisterChannel(_playerSession, _playerCallback);

        Assert.True(isRegistered);
    }

    [Fact]
    public void RegisterChannel_LostWhileRegistering_ReturnsFalse()
    {
        _playerCallback.IsLostWhenWatched = true;

        bool isRegistered = _registry.RegisterChannel(_playerSession, _playerCallback);

        Assert.False(isRegistered);
    }

    [Fact]
    public void RegisterChannel_LostWhileRegistering_LeavesThePlayerDisconnected()
    {
        _playerCallback.IsLostWhenWatched = true;

        _registry.RegisterChannel(_playerSession, _playerCallback);

        Assert.False(_registry.IsConnected(_playerSession));
    }

    [Fact]
    public void RegisterChannel_SameChannelAgain_ReturnsTrue()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);

        bool isRegistered = _registry.RegisterChannel(_playerSession, _playerCallback);

        Assert.True(isRegistered);
    }

    [Fact]
    public void RegisterChannel_ChannelAlreadyClosed_ReturnsFalse()
    {
        _playerCallback.State = CommunicationState.Closed;

        bool isRegistered = _registry.RegisterChannel(_playerSession, _playerCallback);

        Assert.False(isRegistered);
    }

    [Fact]
    public void RegisterChannel_LateChannelAlreadyClosed_KeepsTheOpenChannel()
    {
        var lateCallback = new FakeNotificationCallback { State = CommunicationState.Closed };
        _registry.RegisterChannel(_playerSession, _playerCallback);

        _registry.RegisterChannel(_playerSession, lateCallback);

        Assert.True(_registry.HasNotificationChannel(PlayerAccountId));
    }

    [Fact]
    public void RegisterChannel_ChannelAlreadyClosed_KeepsNoChannel()
    {
        _playerCallback.State = CommunicationState.Closed;

        _registry.RegisterChannel(_playerSession, _playerCallback);

        Assert.False(_registry.HasNotificationChannel(PlayerAccountId));
    }

    [Fact]
    public void CloseSessionChannels_ClosedSession_AbortsItsChannel()
    {
        RegisterBothPlayers();

        _registry.CloseSessionChannels(_playerSessionOnly);

        Assert.True(_playerCallback.IsAborted);
    }

    [Fact]
    public void CloseSessionChannels_ClosedSession_RemovesItsPlayer()
    {
        RegisterBothPlayers();

        _registry.CloseSessionChannels(_playerSessionOnly);

        Assert.False(_registry.HasNotificationChannel(PlayerAccountId));
    }

    [Fact]
    public void CloseSessionChannels_ClosedSession_ReportsPlayerDisconnected()
    {
        RegisterBothPlayers();
        _registry.PlayerDisconnected += RecordDisconnection;

        _registry.CloseSessionChannels(_playerSessionOnly);

        Assert.Equal((_registry, PlayerAccountId, false), _disconnection);
    }

    [Fact]
    public void CloseSessionChannels_ClosedSession_SaysThatTheSessionWasClosed()
    {
        RegisterBothPlayers();
        bool isSessionClosed = false;
        _registry.PlayerDisconnected += (_, e) => isSessionClosed = e.IsSessionClosed;

        _registry.CloseSessionChannels(_playerSessionOnly);

        Assert.True(isSessionClosed);
    }

    [Fact]
    public void ChannelClosed_OpenSession_SaysThatTheSessionIsStillOpen()
    {
        RegisterBothPlayers();
        bool isSessionClosed = true;
        _registry.PlayerDisconnected += (_, e) => isSessionClosed = e.IsSessionClosed;

        _playerCallback.RaiseClosed();

        Assert.False(isSessionClosed);
    }

    [Fact]
    public void CloseSessionChannels_SessionOfOtherPlayer_KeepsTheChannel()
    {
        RegisterBothPlayers();

        _registry.CloseSessionChannels(_playerSessionOnly);

        Assert.False(_friendCallback.IsAborted);
    }

    [Fact]
    public void CloseSessionChannels_UnknownSession_KeepsEveryChannel()
    {
        RegisterBothPlayers();

        _registry.CloseSessionChannels(_missingSessionOnly);

        Assert.Equal(TwoListeners, _registry.CountListeners());
    }

    [Fact]
    public void CloseSessionChannels_OneOfTwoDevices_KeepsTheOtherDevice()
    {
        RegisterBothDevices();

        _registry.CloseSessionChannels(_playerSessionOnly);

        Assert.False(_secondDeviceCallback.IsAborted);
    }

    [Fact]
    public void CloseSessionChannels_IdleDevice_AbortsItsChannel()
    {
        RegisterBothDevices();

        _registry.CloseSessionChannels(_secondDeviceSessionOnly);

        Assert.True(_secondDeviceCallback.IsAborted);
    }

    [Fact]
    public void CloseSessionChannels_NullSessionIds_ThrowsArgumentNullException()
    {
        Action closeSessionChannels = () => _registry.CloseSessionChannels(null!);

        Assert.Throws<ArgumentNullException>("sessionIds", closeSessionChannels);
    }

    [Fact]
    public void CloseAccountChannels_ConnectedPlayer_AbortsTheirChannel()
    {
        RegisterBothPlayers();

        _registry.CloseAccountChannels(PlayerAccountId);

        Assert.True(_playerCallback.IsAborted);
    }

    [Fact]
    public void CloseAccountChannels_TwoDevices_AbortsTheIdleOneToo()
    {
        RegisterBothDevices();

        _registry.CloseAccountChannels(PlayerAccountId);

        Assert.True(_secondDeviceCallback.IsAborted);
    }

    [Fact]
    public void CloseAccountChannels_OtherPlayer_KeepsTheChannel()
    {
        RegisterBothPlayers();

        _registry.CloseAccountChannels(PlayerAccountId);

        Assert.False(_friendCallback.IsAborted);
    }

    [Fact]
    public void CloseAccountChannels_PlayerWithoutChannel_DoesNotThrow()
    {
        Action closeAccountChannels = () => _registry.CloseAccountChannels(MissingAccountId);

        Exception? exception = Record.Exception(closeAccountChannels);

        Assert.Null(exception);
    }

    [Fact]
    public void IsPlayerConnected_RegisteredPlayer_ReturnsTrue()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);

        bool isConnected = _registry.IsPlayerConnected(PlayerAccountId);

        Assert.True(isConnected);
    }

    [Fact]
    public void IsPlayerConnected_UnknownPlayer_ReturnsFalse()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);

        bool isConnected = _registry.IsPlayerConnected(MissingAccountId);

        Assert.False(isConnected);
    }

    [Fact]
    public void IsConnected_RegisteredSession_ReturnsTrue()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);

        bool isConnected = _registry.IsConnected(_playerSession);

        Assert.True(isConnected);
    }

    [Fact]
    public void IsConnected_OtherSessionOfSamePlayer_ReturnsFalse()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);

        bool isConnected = _registry.IsConnected(_secondDeviceSession);

        Assert.False(isConnected);
    }

    [Fact]
    public void IsConnected_NullSession_ThrowsArgumentNullException()
    {
        Action isConnected = () => _registry.IsConnected(null!);

        Assert.Throws<ArgumentNullException>("session", isConnected);
    }

    [Fact]
    public void HasChosenAnotherDevice_MatchMovedToTheOtherDevice_ReturnsTrue()
    {
        RegisterBothDevices();
        _registry.MoveTo(_secondDeviceSession);

        bool hasChosenAnother = _registry.HasChosenAnotherDevice(_playerSession);

        Assert.True(hasChosenAnother);
    }

    [Fact]
    public void HasChosenAnotherDevice_MatchMovedToThisDevice_ReturnsFalse()
    {
        RegisterBothDevices();
        _registry.MoveTo(_secondDeviceSession);

        bool hasChosenAnother = _registry.HasChosenAnotherDevice(_secondDeviceSession);

        Assert.False(hasChosenAnother);
    }

    [Fact]
    public void HasChosenAnotherDevice_OtherDeviceKeepsPlaying_ReturnsTrue()
    {
        RegisterBothDevices();
        _registry.MoveTo(_playerSession);

        bool hasChosenAnother = _registry.HasChosenAnotherDevice(_secondDeviceSession);

        Assert.True(hasChosenAnother);
    }

    [Fact]
    public void HasChosenAnotherDevice_OtherDeviceOnlyConnected_ReturnsFalse()
    {
        RegisterBothDevices();

        bool hasChosenAnother = _registry.HasChosenAnotherDevice(_secondDeviceSession);

        Assert.False(hasChosenAnother);
    }

    [Fact]
    public void HasChosenAnotherDevice_ChosenDeviceClosed_ReturnsFalse()
    {
        RegisterBothDevices();
        _registry.MoveTo(_secondDeviceSession);
        _secondDeviceCallback.RaiseClosed();

        bool hasChosenAnother = _registry.HasChosenAnotherDevice(_playerSession);

        Assert.False(hasChosenAnother);
    }

    [Fact]
    public void HasChosenAnotherDevice_PlayerWithoutDevices_ReturnsFalse()
    {
        bool hasChosenAnother = _registry.HasChosenAnotherDevice(_playerSession);

        Assert.False(hasChosenAnother);
    }

    [Fact]
    public void HasChosenAnotherDevice_NullSession_ThrowsArgumentNullException()
    {
        Action hasChosenAnother = () => _registry.HasChosenAnotherDevice(null!);

        Assert.Throws<ArgumentNullException>("session", hasChosenAnother);
    }

    [Fact]
    public void MoveTo_NullSession_ThrowsArgumentNullException()
    {
        Action moveTo = () => _registry.MoveTo(null!);

        Assert.Throws<ArgumentNullException>("session", moveTo);
    }

    [Fact]
    public void MoveTo_OtherDevice_TellsPreviousDeviceItWasTakenOver()
    {
        RegisterBothDevices();

        _registry.MoveTo(_secondDeviceSession);

        Assert.Equal(_now, ReadNotification<MatchTakenOverNotification>(_playerCallback).OccurredAt);
    }

    [Fact]
    public void MoveTo_OtherDevice_SendsItNoTakeover()
    {
        RegisterBothDevices();

        _registry.MoveTo(_secondDeviceSession);

        Assert.Empty(_secondDeviceCallback.Notifications);
    }

    [Fact]
    public void MoveTo_OtherDevice_SendsLaterGameNotificationsToIt()
    {
        RegisterBothDevices();
        _registry.MoveTo(_secondDeviceSession);

        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Assert.Equal(MatchId, ReadNotification<DrawRejectedNotification>(_secondDeviceCallback).MatchId);
    }

    [Fact]
    public void MoveTo_OtherDevice_EndsPlayerSearch()
    {
        RegisterBothDevices();

        _registry.MoveTo(_secondDeviceSession);

        _matchmakingPool.Received(1).TryRemove(PlayerAccountId);
    }

    [Fact]
    public void MoveTo_PlayingDevice_SendsNoTakeover()
    {
        RegisterBothDevices();

        _registry.MoveTo(_playerSession);

        Assert.Empty(_playerCallback.Notifications);
    }

    [Fact]
    public void MoveTo_PlayingDevice_KeepsPlayerSearch()
    {
        RegisterBothDevices();

        _registry.MoveTo(_playerSession);

        _matchmakingPool.DidNotReceiveWithAnyArgs().TryRemove(default);
    }

    [Fact]
    public void MoveTo_DeviceNotConnectedYet_PlaysThereOnceConnected()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);
        _registry.MoveTo(_secondDeviceSession);
        _registry.RegisterChannel(_secondDeviceSession, _secondDeviceCallback);

        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Assert.Equal(MatchId, ReadNotification<DrawRejectedNotification>(_secondDeviceCallback).MatchId);
    }

    [Fact]
    public void MoveTo_PreviousDeviceAlreadyClosed_KeepsPlayerSearch()
    {
        RegisterBothDevices();
        _playerCallback.RaiseClosed();
        _matchmakingPool.ClearReceivedCalls();

        _registry.MoveTo(_secondDeviceSession);

        _matchmakingPool.DidNotReceiveWithAnyArgs().TryRemove(default);
    }

    [Fact]
    public void MoveTo_PlayerWithoutDevices_KeepsPlayerDisconnected()
    {
        _registry.MoveTo(_playerSession);

        Assert.Equal(NoListeners, _registry.CountListeners());
    }

    [Fact]
    public void SendPersonalNotifications_TwoDevices_ReachTheIdleOne()
    {
        RegisterFriendDevices();

        SendPersonalNotifications();

        Assert.Equal(_personalNotificationTypes, ListReceivedTypes(_secondDeviceCallback));
    }

    [Fact]
    public void SendPersonalNotifications_TwoDevices_ReachThePlayingOne()
    {
        RegisterFriendDevices();

        SendPersonalNotifications();

        Assert.Equal(_personalNotificationTypes, ListReceivedTypes(_friendCallback));
    }

    [Fact]
    public void SendGameNotifications_TwoDevices_ReachThePlayingOne()
    {
        RegisterFriendDevices();

        SendGameNotifications();

        Assert.Equal(_gameNotificationTypes, ListReceivedTypes(_friendCallback));
    }

    [Fact]
    public void SendGameNotifications_TwoDevices_SkipTheIdleOne()
    {
        RegisterFriendDevices();

        SendGameNotifications();

        Assert.Empty(_secondDeviceCallback.Notifications);
    }

    [Fact]
    public void Broadcast_SenderWithTwoDevices_SkipsBoth()
    {
        RegisterBothDevices();

        _registry.Broadcast(CreatePostedLine());

        Assert.Empty(_playerCallback.Notifications.Concat(_secondDeviceCallback.Notifications));
    }

    [Fact]
    public void ChannelClosed_IdleDevice_KeepsPlayerSearch()
    {
        RegisterBothDevices();

        _secondDeviceCallback.RaiseClosed();

        _matchmakingPool.DidNotReceiveWithAnyArgs().TryRemove(default);
    }

    [Fact]
    public void ChannelClosed_IdleDevice_RaisesNoDisconnection()
    {
        _registry.PlayerDisconnected += RecordDisconnection;
        RegisterBothDevices();

        _secondDeviceCallback.RaiseClosed();

        Assert.Equal(default, _disconnection);
    }

    [Fact]
    public void ChannelClosed_PlayingDeviceOfTwo_RaisesDisconnectionWithOtherDevices()
    {
        _registry.PlayerDisconnected += RecordDisconnection;
        RegisterBothDevices();

        _playerCallback.RaiseClosed();

        Assert.Equal((_registry, PlayerAccountId, true), _disconnection);
    }

    [Fact]
    public void ChannelClosed_PlayingDeviceOfTwo_EndsPlayerSearch()
    {
        RegisterBothDevices();

        _playerCallback.RaiseClosed();

        _matchmakingPool.Received(1).TryRemove(PlayerAccountId);
    }

    [Fact]
    public void ChannelClosed_PlayingDeviceOfTwo_KeepsPlayerPresent()
    {
        RegisterBothDevices();

        _playerCallback.RaiseClosed();

        _presenceReporter.DidNotReceiveWithAnyArgs().ReportDisconnected(default);
    }

    [Fact]
    public void ChannelClosed_PlayingDeviceOfTwo_SendsNoGameNotificationToIdleDevice()
    {
        RegisterBothDevices();
        _playerCallback.RaiseClosed();

        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Assert.Empty(_secondDeviceCallback.Notifications);
    }

    [Fact]
    public void ChannelClosed_LastDeviceNotPlaying_RaisesDisconnectionWithoutOtherDevices()
    {
        _registry.PlayerDisconnected += RecordDisconnection;
        RegisterBothDevices();
        _playerCallback.RaiseClosed();

        _secondDeviceCallback.RaiseClosed();

        Assert.Equal((_registry, PlayerAccountId, false), _disconnection);
    }

    [Fact]
    public void ChannelClosed_PlayMovedToDeviceNotConnectedYet_RaisesNoDisconnection()
    {
        _registry.PlayerDisconnected += RecordDisconnection;
        _registry.RegisterChannel(_playerSession, _playerCallback);
        _registry.MoveTo(_secondDeviceSession);

        _playerCallback.RaiseClosed();

        Assert.Equal(default, _disconnection);
    }

    [Fact]
    public void ChannelClosed_OtherDeviceTakesPlayMeanwhile_KeepsItsSearch()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);
        _presenceReporter
            .When(reporter => reporter.ReportDisconnected(PlayerAccountId))
            .Do(_ => _registry.RegisterChannel(_secondDeviceSession, _secondDeviceCallback));

        _playerCallback.RaiseClosed();

        _matchmakingPool.DidNotReceiveWithAnyArgs().TryRemove(default);
    }

    [Fact]
    public void CloseAccountChannels_TwoDevices_ReportsPlayerDisconnectedOnce()
    {
        RegisterBothDevices();

        _registry.CloseAccountChannels(PlayerAccountId);

        _presenceReporter.Received(1).ReportDisconnected(PlayerAccountId);
    }

    [Fact]
    public void ChannelClosed_LastDevice_ReportsPlayerDisconnected()
    {
        RegisterBothDevices();
        _playerCallback.RaiseClosed();

        _secondDeviceCallback.RaiseClosed();

        _presenceReporter.Received(1).ReportDisconnected(PlayerAccountId);
    }

    [Fact]
    public void RegisterChannel_PlayingDeviceComesBack_PlaysThereAgain()
    {
        var newCallback = new FakeNotificationCallback();
        RegisterBothDevices();
        _playerCallback.RaiseClosed();
        _registry.RegisterChannel(_playerSession, newCallback);

        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Assert.Equal(MatchId, ReadNotification<DrawRejectedNotification>(newCallback).MatchId);
    }

    [Fact]
    public void ChannelClosed_RegisteredPlayer_RemovesPlayerChannel()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);

        _playerCallback.RaiseClosed();

        Assert.False(_registry.HasNotificationChannel(PlayerAccountId));
    }

    [Fact]
    public void ChannelFaulted_RegisteredPlayer_RemovesPlayerChannel()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);

        _playerCallback.RaiseFaulted();

        Assert.False(_registry.HasNotificationChannel(PlayerAccountId));
    }

    [Fact]
    public void ChannelClosed_ReplacedChannel_KeepsNewChannel()
    {
        var newCallback = new FakeNotificationCallback();
        _registry.RegisterChannel(_playerSession, _playerCallback);
        _registry.RegisterChannel(_playerSession, newCallback);

        _playerCallback.RaiseClosed();

        Assert.True(_registry.HasNotificationChannel(PlayerAccountId));
    }

    [Fact]
    public void ChannelClosed_RegisteredPlayer_ReportsPlayerDisconnected()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);

        _playerCallback.RaiseClosed();

        _presenceReporter.Received(1).ReportDisconnected(PlayerAccountId);
    }

    [Fact]
    public void ChannelClosed_RegisteredPlayer_EndsPlayerSearch()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);

        _playerCallback.RaiseClosed();

        _matchmakingPool.Received(1).TryRemove(PlayerAccountId);
    }

    [Fact]
    public void ChannelClosed_RegisteredPlayer_RaisesPlayerDisconnectedFromRegistry()
    {
        _registry.PlayerDisconnected += RecordDisconnection;
        _registry.RegisterChannel(_playerSession, _playerCallback);

        _playerCallback.RaiseClosed();

        Assert.Equal((_registry, PlayerAccountId, false), _disconnection);
    }

    [Fact]
    public void ChannelFaulted_AfterChannelClosed_ReportsDisconnectionOnce()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);
        _playerCallback.RaiseClosed();

        _playerCallback.RaiseFaulted();

        _presenceReporter.ReceivedWithAnyArgs(1).ReportDisconnected(default);
    }

    [Fact]
    public void NotifyDrawRejected_ChannelCommunicationFails_AbortsChannel()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);
        _playerCallback.Failure = new CommunicationException();

        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Assert.True(_playerCallback.IsAborted);
    }

    [Fact]
    public void NotifyDrawRejected_ChannelCommunicationFails_RemovesPlayerChannel()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);
        _playerCallback.Failure = new CommunicationException();

        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Assert.False(_registry.HasNotificationChannel(PlayerAccountId));
    }

    [Fact]
    public void NotifyDrawRejected_ChannelTimesOut_AbortsChannel()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);
        _playerCallback.Failure = new TimeoutException();

        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Assert.True(_playerCallback.IsAborted);
    }

    [Fact]
    public void NotifyDrawRejected_ChannelTimesOut_RemovesPlayerChannel()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);
        _playerCallback.Failure = new TimeoutException();

        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Assert.False(_registry.HasNotificationChannel(PlayerAccountId));
    }

    [Fact]
    public void NotifyDrawRejected_ChannelAlreadyDisposed_RemovesPlayerChannel()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);
        _playerCallback.Failure = new ObjectDisposedException(ChannelName);

        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Assert.False(_registry.HasNotificationChannel(PlayerAccountId));
    }

    [Fact]
    public void NotifyDrawRejected_ChannelAlreadyDisposed_DoesNotAbortChannel()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);
        _playerCallback.Failure = new ObjectDisposedException(ChannelName);

        _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Assert.False(_playerCallback.IsAborted);
    }

    [Fact]
    public void NotifyDrawRejected_PlayerWithoutChannel_DoesNotThrow()
    {
        Action notifyDrawRejected = () => _registry.NotifyDrawRejected(MatchId, _playerOnly);

        Exception? exception = Record.Exception(notifyDrawRejected);

        Assert.Null(exception);
    }

    [Fact]
    public void Broadcast_NullPostedLine_ThrowsArgumentNullException()
    {
        Action broadcast = () => _registry.Broadcast(null!);

        Assert.Throws<ArgumentNullException>("postedLine", broadcast);
    }

    [Fact]
    public void Broadcast_PostedLine_SendsLineToOtherPlayers()
    {
        RegisterBothPlayers();

        _registry.Broadcast(CreatePostedLine());

        Assert.Equal(
            (MessageId, PlayerNickname, MessageText, _sentAt),
            SummarizeChat(ReadNotification<ChatMessageNotification>(_friendCallback)));
    }

    [Fact]
    public void Broadcast_ConnectedGuest_SkipsTheGuest()
    {
        RegisterPlayerAndGuest();

        _registry.Broadcast(CreatePostedLine());

        Assert.Empty(_friendCallback.Notifications);
    }

    [Fact]
    public void CountListeners_ConnectedGuest_CountsOnlyTheRegisteredPlayer()
    {
        RegisterPlayerAndGuest();

        int listenerCount = _registry.CountListeners();

        Assert.Equal(OneListener, listenerCount);
    }

    [Fact]
    public void NotifyMatchFound_ConnectedGuest_StillReachesTheGuest()
    {
        RegisterPlayerAndGuest();

        _registry.NotifyMatchFound(CreateMatch());

        Assert.Single(_friendCallback.Notifications);
    }

    [Fact]
    public void Broadcast_PostedLine_SkipsSender()
    {
        RegisterBothPlayers();

        _registry.Broadcast(CreatePostedLine());

        Assert.Empty(_playerCallback.Notifications);
    }

    [Fact]
    public void NotifyMatchFound_NullCreatedMatch_ThrowsArgumentNullException()
    {
        Action notifyMatchFound = () => _registry.NotifyMatchFound(null!);

        Assert.Throws<ArgumentNullException>("createdMatch", notifyMatchFound);
    }

    [Fact]
    public void NotifyMatchFound_AbsentPlayer_ReportsTheDisconnection()
    {
        _registry.RegisterChannel(_friendSession, _friendCallback);
        _registry.PlayerDisconnected += RecordDisconnection;

        _registry.NotifyMatchFound(CreateMatch());

        Assert.Equal((_registry, PlayerAccountId, false), _disconnection);
    }

    [Fact]
    public void NotifyMatchFound_AbsentPlayerWithAnotherDevice_ReportsTheOtherDevice()
    {
        _registry.RegisterChannel(_friendSession, _friendCallback);
        RegisterBothDevices();
        _playerCallback.RaiseClosed();
        _registry.PlayerDisconnected += RecordDisconnection;

        _registry.NotifyMatchFound(CreateMatch());

        Assert.Equal((_registry, PlayerAccountId, true), _disconnection);
    }

    [Fact]
    public void NotifyMatchFound_BothConnected_ReportsNoDisconnection()
    {
        RegisterBothPlayers();
        _registry.PlayerDisconnected += RecordDisconnection;

        _registry.NotifyMatchFound(CreateMatch());

        Assert.Equal(default, _disconnection);
    }

    [Fact]
    public void NotifyMatchFound_CreatedMatch_SendsMatchFormat()
    {
        RegisterBothPlayers();

        _registry.NotifyMatchFound(CreateMatch());

        Assert.Equal(
            (MatchId, FakeGameModes.ClassicBoardSize, FakeGameModes.CreateClassic().WallsPerPlayer, MatchClockMinutes, _now),
            SummarizeFormat(ReadNotification<MatchFoundNotification>(_playerCallback)));
    }

    [Fact]
    public void NotifyMatchFound_CreatedMatch_NotifiesEveryParticipant()
    {
        RegisterBothPlayers();

        _registry.NotifyMatchFound(CreateMatch());

        Assert.Equal(MatchId, ReadNotification<MatchFoundNotification>(_friendCallback).MatchId);
    }

    [Fact]
    public void NotifyMatchFound_CreatedMatch_ListsParticipantsInTurnOrder()
    {
        RegisterBothPlayers();

        _registry.NotifyMatchFound(CreateMatch());

        Assert.Equal(_participants, ListParticipants(ReadNotification<MatchFoundNotification>(_playerCallback)));
    }

    [Fact]
    public void NotifyMatchFound_ParticipantWithAvatar_SendsSameIconAndPhoto()
    {
        RegisterBothPlayers();

        _registry.NotifyMatchFound(CreateMatch());

        MatchFoundParticipant friend = ReadNotification<MatchFoundNotification>(_playerCallback).Participants![1];
        Assert.Equal((FriendIconId, FriendPhotoId), (friend.IconId, friend.PhotoId));
    }

    [Fact]
    public void NotifyMatchChatMessage_NullRecipients_ThrowsArgumentNullException()
    {
        Action notifyMatchChatMessage = () => _registry.NotifyMatchChatMessage(MatchId, null!, CreatePostedLine());

        Assert.Throws<ArgumentNullException>("recipientAccountIds", notifyMatchChatMessage);
    }

    [Fact]
    public void NotifyMatchChatMessage_NullPostedLine_ThrowsArgumentNullException()
    {
        Action notifyMatchChatMessage = () => _registry.NotifyMatchChatMessage(MatchId, _bothPlayers, null!);

        Assert.Throws<ArgumentNullException>("postedLine", notifyMatchChatMessage);
    }

    [Fact]
    public void NotifyMatchChatMessage_PostedLine_SendsLineToRecipients()
    {
        RegisterBothPlayers();

        _registry.NotifyMatchChatMessage(MatchId, _bothPlayers, CreatePostedLine());

        Assert.Equal(
            (MatchId, MessageId, PlayerNickname, MessageText, _sentAt),
            SummarizeMatchChat(ReadNotification<MatchChatMessageNotification>(_friendCallback)));
    }

    [Fact]
    public void NotifyParticipationEnded_NullRecipients_ThrowsArgumentNullException()
    {
        Action notifyParticipationEnded = () => _registry.NotifyParticipationEnded(
            MatchId,
            null!,
            CreateParticipationEndNotice());

        Assert.Throws<ArgumentNullException>("recipientAccountIds", notifyParticipationEnded);
    }

    [Fact]
    public void NotifyParticipationEnded_NullNotice_ThrowsArgumentNullException()
    {
        Action notifyParticipationEnded = () => _registry.NotifyParticipationEnded(MatchId, _bothPlayers, null!);

        Assert.Throws<ArgumentNullException>("notice", notifyParticipationEnded);
    }

    [Fact]
    public void NotifyParticipationEnded_Notice_SendsMatchAtClockTime()
    {
        RegisterBothPlayers();

        _registry.NotifyParticipationEnded(MatchId, _bothPlayers, CreateParticipationEndNotice());

        ParticipationEndedNotification notification = ReadNotification<ParticipationEndedNotification>(_friendCallback);
        Assert.Equal((MatchId, _now), (notification.MatchId, notification.OccurredAt));
    }

    [Fact]
    public void NotifyMatchEnded_NullRecipients_ThrowsArgumentNullException()
    {
        Action notifyMatchEnded = () => _registry.NotifyMatchEnded(MatchId, null!, CreateMatchEndNotice());

        Assert.Throws<ArgumentNullException>("recipientAccountIds", notifyMatchEnded);
    }

    [Fact]
    public void NotifyMatchEnded_NullNotice_ThrowsArgumentNullException()
    {
        Action notifyMatchEnded = () => _registry.NotifyMatchEnded(MatchId, _bothPlayers, null!);

        Assert.Throws<ArgumentNullException>("notice", notifyMatchEnded);
    }

    [Fact]
    public void NotifyMatchEnded_Notice_SendsMatchAtClockTime()
    {
        RegisterBothPlayers();

        _registry.NotifyMatchEnded(MatchId, _bothPlayers, CreateMatchEndNotice());

        MatchEndedNotification notification = ReadNotification<MatchEndedNotification>(_friendCallback);
        Assert.Equal((MatchId, _now), (notification.MatchId, notification.OccurredAt));
    }

    [Fact]
    public void NotifyPawnMoved_NullRecipients_ThrowsArgumentNullException()
    {
        Action notifyPawnMoved = () => _registry.NotifyPawnMoved(MatchId, null!, CreatePawnMoveNotice());

        Assert.Throws<ArgumentNullException>("recipientAccountIds", notifyPawnMoved);
    }

    [Fact]
    public void NotifyPawnMoved_NullNotice_ThrowsArgumentNullException()
    {
        Action notifyPawnMoved = () => _registry.NotifyPawnMoved(MatchId, _bothPlayers, null!);

        Assert.Throws<ArgumentNullException>("notice", notifyPawnMoved);
    }

    [Fact]
    public void NotifyPawnMoved_Notice_SendsSameMove()
    {
        RegisterBothPlayers();

        _registry.NotifyPawnMoved(MatchId, _bothPlayers, CreatePawnMoveNotice());

        Assert.Equal(
            (MatchId, PlayerNickname, FromSquare, ToSquare),
            SummarizePawnMove(ReadNotification<PawnMovedNotification>(_friendCallback)));
    }

    [Fact]
    public void NotifyPawnMoved_Notice_SendsNextTurnAtClockTime()
    {
        RegisterBothPlayers();

        _registry.NotifyPawnMoved(MatchId, _bothPlayers, CreatePawnMoveNotice());

        Assert.Equal(
            (SecondTurnOrder, NextMoveNumber, RemainingClockMilliseconds, _now),
            SummarizeNextTurn(ReadNotification<PawnMovedNotification>(_friendCallback)));
    }

    [Fact]
    public void NotifyWallPlaced_NullRecipients_ThrowsArgumentNullException()
    {
        Action notifyWallPlaced = () => _registry.NotifyWallPlaced(MatchId, null!, CreateWallNotice(WallOrientation.Vertical));

        Assert.Throws<ArgumentNullException>("recipientAccountIds", notifyWallPlaced);
    }

    [Fact]
    public void NotifyWallPlaced_NullNotice_ThrowsArgumentNullException()
    {
        Action notifyWallPlaced = () => _registry.NotifyWallPlaced(MatchId, _bothPlayers, null!);

        Assert.Throws<ArgumentNullException>("notice", notifyWallPlaced);
    }

    [Fact]
    public void NotifyWallPlaced_Notice_SendsSameWall()
    {
        RegisterBothPlayers();

        _registry.NotifyWallPlaced(MatchId, _bothPlayers, CreateWallNotice(WallOrientation.Vertical));

        Assert.Equal(
            (MatchId, PlayerNickname, Groove, RemainingWalls),
            SummarizeWall(ReadNotification<WallPlacedNotification>(_friendCallback)));
    }

    [Fact]
    public void NotifyWallPlaced_Notice_SendsNextTurnAtClockTime()
    {
        RegisterBothPlayers();

        _registry.NotifyWallPlaced(MatchId, _bothPlayers, CreateWallNotice(WallOrientation.Vertical));

        Assert.Equal(
            (SecondTurnOrder, NextMoveNumber, RemainingClockMilliseconds, _now),
            SummarizeNextTurn(ReadNotification<WallPlacedNotification>(_friendCallback)));
    }

    [Theory]
    [MemberData(nameof(Orientations))]
    public void NotifyWallPlaced_AnyOrientation_SendsSameOrientation(
        WallOrientation orientation,
        ContractWallOrientation expectedOrientation)
    {
        RegisterBothPlayers();

        _registry.NotifyWallPlaced(MatchId, _bothPlayers, CreateWallNotice(orientation));

        Assert.Equal(expectedOrientation, ReadNotification<WallPlacedNotification>(_friendCallback).Orientation);
    }

    [Fact]
    public void NotifyWallPlaced_UnknownOrientation_ThrowsArgumentOutOfRangeException()
    {
        Action notifyWallPlaced = () => _registry.NotifyWallPlaced(MatchId, _bothPlayers, CreateWallNotice(UnknownOrientation));

        Assert.Throws<ArgumentOutOfRangeException>(notifyWallPlaced);
    }

    [Fact]
    public void NotifyOpponentDisconnected_NullRecipients_ThrowsArgumentNullException()
    {
        var disconnection = new OpponentDisconnection(FirstTurnOrder, _disconnectedAt);
        Action notifyOpponentDisconnected = () => _registry.NotifyOpponentDisconnected(MatchId, null!, disconnection);

        Assert.Throws<ArgumentNullException>("recipientAccountIds", notifyOpponentDisconnected);
    }

    [Fact]
    public void NotifyOpponentDisconnected_NullDisconnection_ThrowsArgumentNullException()
    {
        Action notifyOpponentDisconnected = () => _registry.NotifyOpponentDisconnected(MatchId, _bothPlayers, null!);

        Assert.Throws<ArgumentNullException>("disconnection", notifyOpponentDisconnected);
    }

    [Fact]
    public void NotifyOpponentDisconnected_Disconnection_SendsSeatAtDisconnectionTime()
    {
        RegisterBothPlayers();
        var disconnection = new OpponentDisconnection(FirstTurnOrder, _disconnectedAt);

        _registry.NotifyOpponentDisconnected(MatchId, _bothPlayers, disconnection);

        OpponentDisconnectedNotification notification =
            ReadNotification<OpponentDisconnectedNotification>(_friendCallback);
        Assert.Equal(
            (MatchId, FirstTurnOrder, _disconnectedAt),
            (notification.MatchId, notification.TurnOrder, notification.OccurredAt));
    }

    [Fact]
    public void NotifyOpponentReconnected_NullRecipients_ThrowsArgumentNullException()
    {
        Action notifyOpponentReconnected = () => _registry.NotifyOpponentReconnected(MatchId, null!, FirstTurnOrder);

        Assert.Throws<ArgumentNullException>("recipientAccountIds", notifyOpponentReconnected);
    }

    [Fact]
    public void NotifyOpponentReconnected_TurnOrder_SendsSeatAtClockTime()
    {
        RegisterBothPlayers();

        _registry.NotifyOpponentReconnected(MatchId, _bothPlayers, FirstTurnOrder);

        OpponentReconnectedNotification notification =
            ReadNotification<OpponentReconnectedNotification>(_friendCallback);
        Assert.Equal(
            (MatchId, FirstTurnOrder, _now),
            (notification.MatchId, notification.TurnOrder, notification.OccurredAt));
    }

    [Fact]
    public void NotifyDrawOffered_NullRecipients_ThrowsArgumentNullException()
    {
        Action notifyDrawOffered = () => _registry.NotifyDrawOffered(MatchId, null!, FirstTurnOrder);

        Assert.Throws<ArgumentNullException>("recipientAccountIds", notifyDrawOffered);
    }

    [Fact]
    public void NotifyDrawOffered_Offerer_SendsOffererAtClockTime()
    {
        RegisterBothPlayers();

        _registry.NotifyDrawOffered(MatchId, _bothPlayers, FirstTurnOrder);

        DrawOfferedNotification notification = ReadNotification<DrawOfferedNotification>(_friendCallback);
        Assert.Equal(
            (MatchId, FirstTurnOrder, _now),
            (notification.MatchId, notification.OffererTurnOrder, notification.OccurredAt));
    }

    [Fact]
    public void NotifyDrawRejected_NullRecipients_ThrowsArgumentNullException()
    {
        Action notifyDrawRejected = () => _registry.NotifyDrawRejected(MatchId, null!);

        Assert.Throws<ArgumentNullException>("recipientAccountIds", notifyDrawRejected);
    }

    [Fact]
    public void NotifyDrawRejected_TwoRecipients_SendsMatchToEachAtClockTime()
    {
        RegisterBothPlayers();

        _registry.NotifyDrawRejected(MatchId, _bothPlayers);

        DrawRejectedNotification notification = ReadNotification<DrawRejectedNotification>(_friendCallback);
        Assert.Equal((MatchId, _now), (notification.MatchId, notification.OccurredAt));
    }

    [Fact]
    public void NotifyDrawExpired_NullRecipients_ThrowsArgumentNullException()
    {
        Action notifyDrawExpired = () => _registry.NotifyDrawExpired(MatchId, null!);

        Assert.Throws<ArgumentNullException>("recipientAccountIds", notifyDrawExpired);
    }

    [Fact]
    public void NotifyDrawExpired_Recipients_SendsMatchAtClockTime()
    {
        RegisterBothPlayers();

        _registry.NotifyDrawExpired(MatchId, _bothPlayers);

        DrawOfferExpiredNotification notification = ReadNotification<DrawOfferExpiredNotification>(_friendCallback);
        Assert.Equal((MatchId, _now), (notification.MatchId, notification.OccurredAt));
    }

    [Fact]
    public void NotifyPresenceRequested_NullRequest_ThrowsArgumentNullException()
    {
        Action notifyPresenceRequested = () => _registry.NotifyPresenceRequested(null!);

        Assert.Throws<ArgumentNullException>("request", notifyPresenceRequested);
    }

    [Fact]
    public void NotifyPresenceRequested_Request_SendsDeadlineToSearcherAtClockTime()
    {
        RegisterBothPlayers();

        _registry.NotifyPresenceRequested(new PresenceRequest(FriendAccountId, _deadline));

        PresenceRequestedNotification notification = ReadNotification<PresenceRequestedNotification>(_friendCallback);
        Assert.Equal((_deadline, _now), (notification.Deadline, notification.OccurredAt));
    }

    [Theory]
    [MemberData(nameof(SearchEndReasons))]
    public void NotifySearchEnded_AnyReason_SendsSameReasonAtClockTime(
        SearchEndReason reason,
        SearchEndedReason expectedReason)
    {
        RegisterBothPlayers();

        _registry.NotifySearchEnded(FriendAccountId, reason);

        SearchEndedNotification notification = ReadNotification<SearchEndedNotification>(_friendCallback);
        Assert.Equal((expectedReason, _now), (notification.Reason, notification.OccurredAt));
    }

    [Fact]
    public void NotifySearchEnded_UnknownReason_ThrowsArgumentOutOfRangeException()
    {
        Action notifySearchEnded = () => _registry.NotifySearchEnded(FriendAccountId, UnknownSearchEndReason);

        Assert.Throws<ArgumentOutOfRangeException>(notifySearchEnded);
    }

    [Fact]
    public void NotifyPresenceChanged_NullRecipients_ThrowsArgumentNullException()
    {
        Action notifyPresenceChanged = () => _registry.NotifyPresenceChanged(
            null!,
            CreatePresenceChange(FriendPresence.Disconnected));

        Assert.Throws<ArgumentNullException>("recipientAccountIds", notifyPresenceChanged);
    }

    [Fact]
    public void NotifyPresenceChanged_NullChange_ThrowsArgumentNullException()
    {
        Action notifyPresenceChanged = () => _registry.NotifyPresenceChanged(_bothPlayers, null!);

        Assert.Throws<ArgumentNullException>("change", notifyPresenceChanged);
    }

    [Fact]
    public void NotifyPresenceChanged_Change_SendsFriendAndLastSeenAtClockTime()
    {
        RegisterBothPlayers();

        _registry.NotifyPresenceChanged(_bothPlayers, CreatePresenceChange(FriendPresence.Disconnected));

        Assert.Equal(
            (PlayerNickname, PlayerFriendCode, _lastSeenAt, _now),
            SummarizePresence(ReadNotification<FriendPresenceNotification>(_friendCallback)));
    }

    [Theory]
    [MemberData(nameof(Presences))]
    public void NotifyPresenceChanged_AnyPresence_SendsSamePresence(
        FriendPresence presence,
        PresenceState expectedPresence)
    {
        RegisterBothPlayers();

        _registry.NotifyPresenceChanged(_bothPlayers, CreatePresenceChange(presence));

        Assert.Equal(expectedPresence, ReadNotification<FriendPresenceNotification>(_friendCallback).Presence);
    }

    [Fact]
    public void NotifyPresenceChanged_UnknownPresence_ThrowsArgumentOutOfRangeException()
    {
        Action notifyPresenceChanged = () => _registry.NotifyPresenceChanged(
            _bothPlayers,
            CreatePresenceChange(UnknownPresence));

        Assert.Throws<ArgumentOutOfRangeException>(notifyPresenceChanged);
    }

    [Fact]
    public void NotifyFriendshipRequested_NullRequest_ThrowsArgumentNullException()
    {
        Action notifyFriendshipRequested = () => _registry.NotifyFriendshipRequested(FriendAccountId, null!);

        Assert.Throws<ArgumentNullException>("request", notifyFriendshipRequested);
    }

    [Fact]
    public void NotifyFriendshipRequested_Request_SendsRequesterAndExpiryAtClockTime()
    {
        RegisterBothPlayers();
        var request = new FriendRequestSummary(CreatePlayerIdentity(), _now, _requestExpiresAt);

        _registry.NotifyFriendshipRequested(FriendAccountId, request);

        FriendRequestNotification notification = ReadNotification<FriendRequestNotification>(_friendCallback);
        Assert.Equal(
            (PlayerNickname, PlayerFriendCode, _requestExpiresAt, _now),
            (notification.RequesterNickname, notification.RequesterFriendCode, notification.ExpiresAt, notification.OccurredAt));
    }

    [Fact]
    public void NotifyFriendshipStarted_NullFriend_ThrowsArgumentNullException()
    {
        Action notifyFriendshipStarted = () => _registry.NotifyFriendshipStarted(FriendAccountId, null!);

        Assert.Throws<ArgumentNullException>("friend", notifyFriendshipStarted);
    }

    [Fact]
    public void NotifyFriendshipStarted_Friend_SendsFriendAtClockTime()
    {
        RegisterBothPlayers();

        _registry.NotifyFriendshipStarted(FriendAccountId, CreatePlayerIdentity());

        FriendshipStartedNotification notification = ReadNotification<FriendshipStartedNotification>(_friendCallback);
        Assert.Equal(
            (PlayerNickname, PlayerFriendCode, _now),
            (notification.FriendNickname, notification.FriendCode, notification.OccurredAt));
    }

    [Fact]
    public void NotifyPrivateMessage_NullDelivery_ThrowsArgumentNullException()
    {
        Action notifyPrivateMessage = () => _registry.NotifyPrivateMessage(null!);

        Assert.Throws<ArgumentNullException>("delivery", notifyPrivateMessage);
    }

    [Fact]
    public void NotifyPrivateMessage_Delivery_SendsMessageToRecipientAtSentTime()
    {
        RegisterBothPlayers();
        var route = new MessageRoute(PlayerAccountId, FriendAccountId);
        Message message = FakeMessages.CreateStoredPrivate(MessageId, route, MessageText, _sentAt);

        _registry.NotifyPrivateMessage(new PrivateMessageDelivery(CreatePlayerIdentity(), message));

        Assert.Equal(
            (MessageId, PlayerNickname, PlayerFriendCode, MessageText, _sentAt),
            SummarizePrivateMessage(ReadNotification<PrivateMessageNotification>(_friendCallback)));
    }

    [Fact]
    public void NotifyPrivateMessage_MessageWithoutRecipient_ThrowsInvalidOperationException()
    {
        var submission = new MatchChatSubmission(MatchId, MessageText);
        var message = Message.CreateForMatch(submission, PlayerAccountId, _sentAt);
        var delivery = new PrivateMessageDelivery(CreatePlayerIdentity(), message);
        Action notifyPrivateMessage = () => _registry.NotifyPrivateMessage(delivery);

        Assert.Throws<InvalidOperationException>(notifyPrivateMessage);
    }

    [Fact]
    public void NotifyRoomUpdated_NullRoom_ThrowsArgumentNullException()
    {
        Action notifyRoomUpdated = () => _registry.NotifyRoomUpdated(null!, PlayerAccountId);

        Assert.Throws<ArgumentNullException>("room", notifyRoomUpdated);
    }

    [Fact]
    public void NotifyRoomUpdated_Room_SendsRoomToOtherMembersAtClockTime()
    {
        RegisterBothPlayers();

        _registry.NotifyRoomUpdated(CreateRoom(), PlayerAccountId);

        RoomUpdatedNotification notification = ReadNotification<RoomUpdatedNotification>(_friendCallback);
        Assert.Equal((RoomCode, _now), (notification.Room?.Code, notification.OccurredAt));
    }

    [Fact]
    public void NotifyRoomUpdated_Room_SkipsMemberWhoChangedIt()
    {
        RegisterBothPlayers();

        _registry.NotifyRoomUpdated(CreateRoom(), PlayerAccountId);

        Assert.Empty(_playerCallback.Notifications);
    }

    [Fact]
    public void NotifyRoomClosed_NullRoom_ThrowsArgumentNullException()
    {
        Action notifyRoomClosed = () => _registry.NotifyRoomClosed(null!, PlayerAccountId);

        Assert.Throws<ArgumentNullException>("room", notifyRoomClosed);
    }

    [Fact]
    public void NotifyRoomClosed_Room_TellsOtherMembersTheHostLeft()
    {
        RegisterBothPlayers();

        _registry.NotifyRoomClosed(CreateRoom(), PlayerAccountId);

        Assert.Equal(
            (RoomCode, RoomClosedReason.HostLeft, _now),
            SummarizeClosedRoom(ReadNotification<RoomClosedNotification>(_friendCallback)));
    }

    [Fact]
    public void NotifyRoomClosed_Room_SkipsHostWhoLeft()
    {
        RegisterBothPlayers();

        _registry.NotifyRoomClosed(CreateRoom(), PlayerAccountId);

        Assert.Empty(_playerCallback.Notifications);
    }

    [Fact]
    public void NotifyIdleRoomClosed_NullRoom_ThrowsArgumentNullException()
    {
        Action notifyIdleRoomClosed = () => _registry.NotifyIdleRoomClosed(null!);

        Assert.Throws<ArgumentNullException>("room", notifyIdleRoomClosed);
    }

    [Fact]
    public void NotifyIdleRoomClosed_Room_TellsEveryMember()
    {
        RegisterBothPlayers();

        _registry.NotifyIdleRoomClosed(CreateRoom());

        Assert.Equal(
            (RoomClosedReason.Idle, RoomClosedReason.Idle),
            (ReadNotification<RoomClosedNotification>(_playerCallback).Reason,
                ReadNotification<RoomClosedNotification>(_friendCallback).Reason));
    }

    [Fact]
    public void NotifyKicked_NullRoom_ThrowsArgumentNullException()
    {
        Action notifyKicked = () => _registry.NotifyKicked(null!, FriendAccountId);

        Assert.Throws<ArgumentNullException>("room", notifyKicked);
    }

    [Fact]
    public void NotifyKicked_Room_TellsKickedPlayerAtClockTime()
    {
        RegisterBothPlayers();

        _registry.NotifyKicked(CreateRoom(), FriendAccountId);

        Assert.Equal(
            (RoomCode, RoomClosedReason.Kicked, _now),
            SummarizeClosedRoom(ReadNotification<RoomClosedNotification>(_friendCallback)));
    }

    [Fact]
    public void NotifyInvited_NullRoom_ThrowsArgumentNullException()
    {
        Action notifyInvited = () => _registry.NotifyInvited(null!, CreateInvitation());

        Assert.Throws<ArgumentNullException>("room", notifyInvited);
    }

    [Fact]
    public void NotifyInvited_NullInvitation_ThrowsArgumentNullException()
    {
        Action notifyInvited = () => _registry.NotifyInvited(CreateRoom(), null!);

        Assert.Throws<ArgumentNullException>("invitation", notifyInvited);
    }

    [Fact]
    public void NotifyInvited_Invitation_SendsHostOptionsAndRemainingTime()
    {
        RegisterBothPlayers();

        _registry.NotifyInvited(CreateRoom(), CreateInvitation());

        Assert.Equal(
            (PlayerNickname, RoomWalls, InvitationSeconds, _now),
            SummarizeInvitation(ReadNotification<RoomInvitationNotification>(_friendCallback)));
    }

    [Fact]
    public void NotifyInvitationEnded_NullEndedInvitation_ThrowsArgumentNullException()
    {
        Action notifyInvitationEnded = () => _registry.NotifyInvitationEnded(null!);

        Assert.Throws<ArgumentNullException>("endedInvitation", notifyInvitationEnded);
    }

    [Theory]
    [MemberData(nameof(HostNotificationsByEndReason))]
    public void NotifyInvitationEnded_AnyReason_TellsHostOnlyWhenInviteeAnswered(
        InvitationEndReason reason,
        int expectedNotificationCount)
    {
        RegisterBothPlayers();

        _registry.NotifyInvitationEnded(CreateEndedInvitation(reason));

        Assert.Equal(expectedNotificationCount, _playerCallback.Notifications.Count);
    }

    [Theory]
    [InlineData(InvitationEndReason.Declined)]
    [InlineData(InvitationEndReason.Expired)]
    [InlineData(InvitationEndReason.Withdrawn)]
    [InlineData(InvitationEndReason.Accepted)]
    public void NotifyInvitationEnded_AnyReason_TellsInvitee(InvitationEndReason reason)
    {
        RegisterBothPlayers();

        _registry.NotifyInvitationEnded(CreateEndedInvitation(reason));

        Assert.Single(_friendCallback.Notifications);
    }

    [Fact]
    public void NotifyInvitationEnded_Declined_SkipsTheIdleDeviceOfTheHost()
    {
        RegisterBothDevices();

        _registry.NotifyInvitationEnded(CreateEndedInvitation(InvitationEndReason.Declined));

        Assert.Empty(_secondDeviceCallback.Notifications);
    }

    [Theory]
    [MemberData(nameof(InvitationEndReasons))]
    public void NotifyInvitationEnded_AnyReason_SendsSameReason(
        InvitationEndReason reason,
        ContractInvitationEndReason expectedReason)
    {
        RegisterBothPlayers();

        _registry.NotifyInvitationEnded(CreateEndedInvitation(reason));

        Assert.Equal(expectedReason, ReadInvitationEnd().Reason);
    }

    [Fact]
    public void NotifyInvitationEnded_Expired_SendsHostAndInviteeAtClockTime()
    {
        RegisterBothPlayers();

        _registry.NotifyInvitationEnded(CreateEndedInvitation(InvitationEndReason.Expired));

        RoomInvitationEndedNotification notification = ReadNotification<RoomInvitationEndedNotification>(_friendCallback);
        Assert.Equal(
            (PlayerNickname, FriendNickname, _now),
            (notification.HostNickname, notification.InviteeNickname, notification.OccurredAt));
    }

    [Fact]
    public void NotifyInvitationEnded_UnknownReason_ThrowsArgumentOutOfRangeException()
    {
        EndedInvitation endedInvitation = CreateEndedInvitation(UnknownInvitationEndReason);
        Action notifyInvitationEnded = () => _registry.NotifyInvitationEnded(endedInvitation);

        Assert.Throws<ArgumentOutOfRangeException>(notifyInvitationEnded);
    }

    [Fact]
    public void NotifySanctionApplied_NullSanction_ThrowsArgumentNullException()
    {
        Action notifySanctionApplied = () => _registry.NotifySanctionApplied(null!);

        Assert.Throws<ArgumentNullException>("sanction", notifySanctionApplied);
    }

    [Theory]
    [MemberData(nameof(SanctionScopes))]
    public void NotifySanctionApplied_AnyScope_SendsSameScope(SanctionScope scope, SanctionAppliedScope expectedScope)
    {
        RegisterBothPlayers();

        _registry.NotifySanctionApplied(new Sanction(FriendAccountId, scope, _sanctionEndsAt));

        Assert.Equal(expectedScope, ReadNotification<SanctionAppliedNotification>(_friendCallback).Scope);
    }

    [Fact]
    public void NotifySanctionApplied_Sanction_SendsEndToSanctionedPlayerAtClockTime()
    {
        RegisterBothPlayers();

        _registry.NotifySanctionApplied(new Sanction(FriendAccountId, SanctionScope.Chat, _sanctionEndsAt));

        SanctionAppliedNotification notification = ReadNotification<SanctionAppliedNotification>(_friendCallback);
        Assert.Equal((_sanctionEndsAt, _now), (notification.EndsAt, notification.OccurredAt));
    }

    private static TNotification ReadNotification<TNotification>(FakeNotificationCallback callback)
        where TNotification : Notification
    {
        IEnumerable<TNotification> notifications = callback.Notifications.OfType<TNotification>();
        return notifications.Single();
    }

    private static PostedChatLine CreatePostedLine()
    {
        var sender = new ConnectedPlayer(PlayerAccountId, PlayerNickname);
        var line = new ChatLine(sender, MessageText, _sentAt);
        return new PostedChatLine(MessageId, line);
    }

    private static PlayerIdentity CreatePlayerIdentity()
    {
        return new PlayerIdentity(PlayerAccountId, PlayerNickname, PlayerFriendCode);
    }

    private static FriendPresenceChange CreatePresenceChange(FriendPresence presence)
    {
        return new FriendPresenceChange(CreatePlayerIdentity(), presence, _lastSeenAt);
    }

    private static ParticipationEndNotice CreateParticipationEndNotice()
    {
        return new ParticipationEndNotice
        {
            EndReason = MatchEndReason.Abandonment,
            DepartingTurnOrder = SecondTurnOrder,
            ActivePlayerCount = ActivePlayerCount,
            IsRanked = false,
            NextTurnOrder = FirstTurnOrder,
            NextMoveNumber = NextMoveNumber,
            MoveCount = MoveCount,
            PlayedSeconds = PlayedSeconds,
            Standings = [],
        };
    }

    private static MatchEndNotice CreateMatchEndNotice()
    {
        return new MatchEndNotice
        {
            EndReason = MatchEndReason.Goal,
            DecidingTurnOrder = FirstTurnOrder,
            IsRanked = false,
            MoveCount = MoveCount,
            PlayedSeconds = PlayedSeconds,
            Standings = [],
        };
    }

    private static PawnMoveNotice CreatePawnMoveNotice()
    {
        return new PawnMoveNotice
        {
            MoverNickname = PlayerNickname,
            FromSquare = FromSquare,
            ToSquare = ToSquare,
            NextTurnOrder = SecondTurnOrder,
            NextMoveNumber = NextMoveNumber,
            RemainingClockMilliseconds = RemainingClockMilliseconds,
        };
    }

    private static WallPlacementNotice CreateWallNotice(WallOrientation orientation)
    {
        return new WallPlacementNotice
        {
            PlacerNickname = PlayerNickname,
            Groove = Groove,
            Orientation = orientation,
            RemainingWalls = RemainingWalls,
            NextTurnOrder = SecondTurnOrder,
            NextMoveNumber = NextMoveNumber,
            RemainingClockMilliseconds = RemainingClockMilliseconds,
        };
    }

    private static RoomSnapshot CreateRoom()
    {
        var identity = new RoomIdentity(RoomId, RoomCode);
        var settings = new RoomSettings(FakeGameModes.CreateClassic(), RoomWalls, RoomClockMinutes);
        var room = new WaitingRoom(identity, settings, new RoomMember(PlayerAccountId, PlayerNickname));
        room.Admit(new RoomMember(FriendAccountId, FriendNickname));
        return RoomSnapshot.Capture(room);
    }

    private static InvitationSnapshot CreateInvitation()
    {
        return new InvitationSnapshot
        {
            AccountId = FriendAccountId,
            Nickname = FriendNickname,
            ExpiresAt = _invitationExpiresAt,
            Avatar = ProfileAvatar.Default,
        };
    }

    private static EndedInvitation CreateEndedInvitation(InvitationEndReason reason)
    {
        return new EndedInvitation(CreateRoom(), CreateInvitation(), reason);
    }

    private static ChatSummary SummarizeChat(ChatMessageNotification notification)
    {
        return (notification.MessageId, notification.SenderNickname, notification.Text, notification.OccurredAt);
    }

    private static MatchChatSummary SummarizeMatchChat(MatchChatMessageNotification notification)
    {
        return (
            notification.MatchId,
            notification.MessageId,
            notification.SenderNickname,
            notification.Text,
            notification.OccurredAt);
    }

    private static MatchFormatSummary SummarizeFormat(MatchFoundNotification notification)
    {
        return (
            notification.MatchId,
            notification.BoardSize,
            notification.WallsPerPlayer,
            notification.ClockMinutes,
            notification.OccurredAt);
    }

    private static ParticipantSummary[] ListParticipants(MatchFoundNotification notification)
    {
        MatchFoundParticipant[] participants = notification.Participants ?? [];
        return [.. participants.Select(SummarizeParticipant)];
    }

    private static ParticipantSummary SummarizeParticipant(MatchFoundParticipant participant)
    {
        return (participant.Nickname, participant.EloRating, participant.TurnOrder);
    }

    private static PawnMoveSummary SummarizePawnMove(PawnMovedNotification notification)
    {
        return (notification.MatchId, notification.MoverNickname, notification.FromSquare, notification.ToSquare);
    }

    private static NextTurnSummary SummarizeNextTurn(PawnMovedNotification notification)
    {
        return (
            notification.NextTurnOrder,
            notification.NextMoveNumber,
            notification.RemainingClockMilliseconds,
            notification.OccurredAt);
    }

    private static NextTurnSummary SummarizeNextTurn(WallPlacedNotification notification)
    {
        return (
            notification.NextTurnOrder,
            notification.NextMoveNumber,
            notification.RemainingClockMilliseconds,
            notification.OccurredAt);
    }

    private static WallSummary SummarizeWall(WallPlacedNotification notification)
    {
        return (notification.MatchId, notification.PlacerNickname, notification.Groove, notification.RemainingWalls);
    }

    private static PresenceSummary SummarizePresence(FriendPresenceNotification notification)
    {
        return (notification.FriendNickname, notification.FriendCode, notification.LastSeenAt, notification.OccurredAt);
    }

    private static PrivateMessageSummary SummarizePrivateMessage(PrivateMessageNotification notification)
    {
        return (
            notification.MessageId,
            notification.SenderNickname,
            notification.SenderFriendCode,
            notification.Text,
            notification.OccurredAt);
    }

    private static ClosedRoomSummary SummarizeClosedRoom(RoomClosedNotification notification)
    {
        return (notification.Code, notification.Reason, notification.OccurredAt);
    }

    private static InvitationSummary SummarizeInvitation(RoomInvitationNotification notification)
    {
        return (
            notification.HostNickname,
            notification.Options?.WallsPerPlayer,
            notification.RemainingSeconds,
            notification.OccurredAt);
    }

    private CreatedMatch CreateMatch()
    {
        var format = new MatchFormat(FakeGameModes.CreateClassic(), MatchClockMinutes);
        CreatedMatchParticipant[] participants =
        [
            new CreatedMatchParticipant(_player, PlayerElo, FirstTurnOrder),
            new CreatedMatchParticipant(_friend, null, SecondTurnOrder),
        ];
        return new CreatedMatch(MatchId, format, participants);
    }

    private RoomInvitationEndedNotification ReadInvitationEnd()
    {
        IEnumerable<Notification?> notifications = _playerCallback.Notifications
            .Concat(_friendCallback.Notifications);
        IEnumerable<RoomInvitationEndedNotification> endedInvitations = notifications
            .OfType<RoomInvitationEndedNotification>();
        return endedInvitations.First();
    }

    private void RecordDisconnection(object? sender, PlayerDisconnectedEventArgs e)
    {
        _disconnection = (sender, e.AccountId, e.HasOtherDevices);
    }

    private void RegisterBothPlayers()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);
        _registry.RegisterChannel(_friendSession, _friendCallback);
    }

    private void RegisterPlayerAndGuest()
    {
        var guestSession = new PlayerSession(FriendSessionId, FriendAccountId)
        {
            IsGuest = true,
        };
        _registry.RegisterChannel(_playerSession, _playerCallback);
        _registry.RegisterChannel(guestSession, _friendCallback);
    }

    private void RegisterBothDevices()
    {
        _registry.RegisterChannel(_playerSession, _playerCallback);
        _registry.RegisterChannel(_secondDeviceSession, _secondDeviceCallback);
    }

    private void RegisterFriendDevices()
    {
        _registry.RegisterChannel(_friendSession, _friendCallback);
        _registry.RegisterChannel(_friendIdleSession, _secondDeviceCallback);
    }

    private static IEnumerable<Type?> ListReceivedTypes(FakeNotificationCallback callback)
    {
        return callback.Notifications.Select(notification => notification?.GetType());
    }

    private void SendPersonalNotifications()
    {
        PlayerIdentity player = CreatePlayerIdentity();
        var request = new FriendRequestSummary(player, _now, _requestExpiresAt);
        var route = new MessageRoute(PlayerAccountId, FriendAccountId);
        Message message = FakeMessages.CreateStoredPrivate(MessageId, route, MessageText, _sentAt);
        _registry.Broadcast(CreatePostedLine());
        _registry.NotifyFriendshipRequested(FriendAccountId, request);
        _registry.NotifyFriendshipStarted(FriendAccountId, player);
        _registry.NotifyPresenceChanged(_bothPlayers, CreatePresenceChange(FriendPresence.Connected));
        _registry.NotifyPrivateMessage(new PrivateMessageDelivery(player, message));
        _registry.NotifyInvited(CreateRoom(), CreateInvitation());
        _registry.NotifyInvitationEnded(CreateEndedInvitation(InvitationEndReason.Withdrawn));
        _registry.NotifySanctionApplied(new Sanction(FriendAccountId, SanctionScope.Chat, _sanctionEndsAt));
    }

    private void SendGameNotifications()
    {
        _registry.NotifyMatchFound(CreateMatch());
        _registry.NotifyMatchChatMessage(MatchId, _bothPlayers, CreatePostedLine());
        _registry.NotifyParticipationEnded(MatchId, _bothPlayers, CreateParticipationEndNotice());
        _registry.NotifyMatchEnded(MatchId, _bothPlayers, CreateMatchEndNotice());
        _registry.NotifyPawnMoved(MatchId, _bothPlayers, CreatePawnMoveNotice());
        _registry.NotifyWallPlaced(MatchId, _bothPlayers, CreateWallNotice(WallOrientation.Vertical));
        _registry.NotifyOpponentDisconnected(MatchId, _bothPlayers, new OpponentDisconnection(FirstTurnOrder, _now));
        _registry.NotifyOpponentReconnected(MatchId, _bothPlayers, FirstTurnOrder);
        _registry.NotifyDrawOffered(MatchId, _bothPlayers, FirstTurnOrder);
        _registry.NotifyDrawRejected(MatchId, _bothPlayers);
        _registry.NotifyDrawExpired(MatchId, _bothPlayers);
        _registry.NotifyPresenceRequested(new PresenceRequest(FriendAccountId, _deadline));
        _registry.NotifySearchEnded(FriendAccountId, SearchEndReason.PresenceExpired);
        _registry.NotifyRoomUpdated(CreateRoom(), PlayerAccountId);
        _registry.NotifyRoomClosed(CreateRoom(), PlayerAccountId);
        _registry.NotifyKicked(CreateRoom(), FriendAccountId);
    }
}
