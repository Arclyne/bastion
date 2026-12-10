using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.ServiceModel;
using Bastion.Client.Networking.Chat;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Networking.Matches.Moves;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Notifications.Chat;
using Bastion.Client.Networking.Notifications.Friends;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Networking.Notifications.Matchmaking;
using Bastion.Client.Networking.Notifications.Rooms;
using Bastion.Client.Networking.PrivateChat;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Reports;
using Bastion.Client.Networking.Rooms;
using Bastion.Contracts.Friends;
using Bastion.Contracts.Notifications;
using Bastion.Contracts.Notifications.Chat;
using Bastion.Contracts.Notifications.Friends;
using Bastion.Contracts.Notifications.Matches;
using Bastion.Contracts.Notifications.Matchmaking;
using Bastion.Contracts.Notifications.Rooms;
using Bastion.Contracts.Rooms;
using Bastion.Domain.Matches;
using Xunit;
using ContractMatchEndReason = Bastion.Contracts.Matches.MatchEndReason;
using ContractWallOrientation = Bastion.Contracts.Matches.WallOrientation;
using InvitationEndingSummary = (
    string? HostNickname,
    string? InviteeNickname,
    Bastion.Client.Networking.Rooms.InvitationEndReason? Reason);
using InvitationSummary = (
    string? HostNickname,
    Bastion.Client.Networking.Rooms.PrivateRoomOptions? Options,
    System.TimeSpan? RemainingTime);
using NextTurnSummary = (byte? NextTurnOrder, short? NextMoveNumber, int? RemainingClockMilliseconds);
using PawnMoveSummary = (
    int? MatchId,
    string? MoverNickname,
    string? ToSquare,
    byte? NextTurnOrder,
    short? NextMoveNumber,
    int? RemainingClockMilliseconds);
using SeatSummary = (int? MatchId, byte? TurnOrder);
using TextsSummary = (string? First, string? Second);
using WallSummary = (
    int? MatchId,
    string? PlacerNickname,
    string? Groove,
    Bastion.Client.Networking.Matches.Moves.PlacedWallOrientation? Orientation,
    byte? RemainingWalls);

namespace Bastion.Client.Tests.Notifications;

public sealed class TestNotificationCallback
{
    private const string FirstNickname = "marta_muros";
    private const byte ParticipantIconId = 9;
    private const string ParticipantPhotoId = "participant-photo";
    private const string SecondNickname = "leo_peon";
    private const string MessageText = "hello";
    private const int ResponseSeconds = 60;
    private const string FriendCode = "MA3R7T";
    private const string SenderFriendCode = "QU7K2P";
    private const int FoundMatchId = 12;
    private const int ChatMatchId = 21;
    private const int AbandonedMatchId = 30;
    private const int NoStandings = 0;
    private const byte ClassicBoardSize = 9;
    private const byte ClassicWallsPerPlayer = 10;
    private const byte ClockMinutes = 5;
    private const short FirstEloRating = 1210;
    private const short SecondEloRating = 1000;
    private const byte FirstTurnOrder = 1;
    private const byte SecondTurnOrder = 2;
    private const string RoomCode = "K7MTQ3";
    private const string HostNickname = "marta_muros";
    private const string GuestNickname = "pedro_peon";
    private const byte RoomWallsPerPlayer = 6;
    private const byte RoomClockMinutes = 3;
    private const int TwoSeats = 2;
    private const int FirstSeatIndex = 0;
    private const int SecondSeatIndex = 1;
    private const int NoParticipants = 0;
    private const int RequestDays = 7;
    private const string TargetSquare = "e2";
    private const string WallGroove = "d5";
    private const byte RemainingWalls = 4;
    private const short ThirdMoveNumber = 3;
    private const int RemainingClockMilliseconds = 45000;
    private const int InvitationSeconds = 30;
    private const byte NoOffererTurnOrder = 0;
    private const SearchEndedReason UnknownSearchEndReason = (SearchEndedReason)99;
    private const ContractWallOrientation UnknownOrientation = (ContractWallOrientation)99;
    private const RoomInvitationEndReason UnknownInvitationEndReason = (RoomInvitationEndReason)99;
    private const SanctionAppliedScope UnknownSanctionScope = (SanctionAppliedScope)99;

    private static readonly DateTime _sentAt = new(2026, 11, 4, 18, 15, 0, DateTimeKind.Utc);

    private readonly NotificationCallback _notificationCallback = new();
    private ChatMessageReceivedEventArgs? _chatMessage;
    private MatchChatMessageReceivedEventArgs? _matchChatMessage;
    private ParticipationEndedEventArgs? _participationEnded;
    private MatchEndedEventArgs? _matchEnded;
    private MatchFoundEventArgs? _matchFound;
    private PresenceRequestedEventArgs? _presenceRequested;
    private SearchEndedEventArgs? _searchEnded;
    private FriendPresenceChangedEventArgs? _friendPresence;
    private FriendRequestReceivedEventArgs? _friendRequest;
    private FriendshipStartedEventArgs? _friendshipStarted;
    private PrivateMessageReceivedEventArgs? _privateMessage;
    private RoomUpdatedEventArgs? _roomUpdated;
    private RoomClosedEventArgs? _roomClosed;
    private SanctionAppliedEventArgs? _sanctionApplied;
    private PawnMovedEventArgs? _pawnMoved;
    private WallPlacedEventArgs? _wallPlaced;
    private OpponentConnectionEventArgs? _opponentConnection;
    private EventArgs? _matchTakenOver;
    private DrawEventArgs? _draw;
    private RoomInvitationReceivedEventArgs? _roomInvitation;
    private RoomInvitationEndedEventArgs? _roomInvitationEnded;

    [Theory]
    [InlineData(SanctionAppliedScope.Chat, SanctionReach.Chat)]
    [InlineData(SanctionAppliedScope.Account, SanctionReach.Account)]
    public void ReceiveNotification_SanctionApplied_RaisesReach(SanctionAppliedScope scope, SanctionReach expectedReach)
    {
        _notificationCallback.SanctionApplied += HandleSanctionApplied;
        var notification = new SanctionAppliedNotification
        {
            Scope = scope,
            EndsAt = _sentAt,
            OccurredAt = _sentAt,
        };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedReach, _sanctionApplied?.Reach);
    }

    [Fact]
    public void CallbackBehavior_Any_ReceivesOneNotificationAtATime()
    {
        CallbackBehaviorAttribute? behavior = typeof(NotificationCallback).GetCustomAttribute<CallbackBehaviorAttribute>();

        Assert.Equal(ConcurrencyMode.Single, behavior?.ConcurrencyMode);
    }

    [Fact]
    public void ReceiveNotification_SanctionApplied_RaisesEnd()
    {
        _notificationCallback.SanctionApplied += HandleSanctionApplied;
        var notification = new SanctionAppliedNotification
        {
            Scope = SanctionAppliedScope.Account,
            EndsAt = _sentAt,
            OccurredAt = _sentAt,
        };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(_sentAt, _sanctionApplied?.EndsAt);
    }

    [Fact]
    public void ReceiveNotification_FriendRequest_RaisesRequesterNickname()
    {
        _notificationCallback.FriendRequestReceived += HandleFriendRequestReceived;
        var notification = new FriendRequestNotification
        {
            RequesterNickname = FirstNickname,
            RequesterFriendCode = FriendCode,
            OccurredAt = _sentAt,
        };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(FirstNickname, _friendRequest?.Request.Player.Nickname);
    }

    [Fact]
    public void ReceiveNotification_FriendshipStarted_RaisesFriendCode()
    {
        _notificationCallback.FriendshipStarted += HandleFriendshipStarted;
        var notification = new FriendshipStartedNotification
        {
            FriendNickname = FirstNickname,
            FriendCode = FriendCode,
            OccurredAt = _sentAt,
        };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(FriendCode, _friendshipStarted?.Friend.FriendCode);
    }

    [Fact]
    public void ReceiveNotification_FriendPresence_RaisesFriendCode()
    {
        _notificationCallback.FriendPresenceChanged += HandleFriendPresenceChanged;
        FriendPresenceNotification notification = CreateFriendPresenceNotification();

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(FriendCode, _friendPresence?.Friend.Friend.FriendCode);
    }

    [Fact]
    public void ReceiveNotification_FriendPresence_RaisesConnectedPresence()
    {
        _notificationCallback.FriendPresenceChanged += HandleFriendPresenceChanged;
        FriendPresenceNotification notification = CreateFriendPresenceNotification();

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(FriendPresence.Connected, _friendPresence?.Friend.Presence);
    }

    [Fact]
    public void ReceiveNotification_PrivateMessage_RaisesText()
    {
        _notificationCallback.PrivateMessageReceived += HandlePrivateMessageReceived;
        var notification = new PrivateMessageNotification
        {
            SenderNickname = FirstNickname,
            SenderFriendCode = SenderFriendCode,
            Text = MessageText,
            OccurredAt = _sentAt,
        };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(MessageText, _privateMessage?.Message.Text);
    }

    [Fact]
    public void ReceiveNotification_ChatMessage_RaisesSenderNickname()
    {
        _notificationCallback.ChatMessageReceived += HandleChatMessageReceived;
        ChatMessageNotification notification = CreateChatMessageNotification(FirstNickname, MessageText);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(FirstNickname, _chatMessage?.Message.Author.Nickname);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public void ReceiveNotification_EnglishOrSpanishSenderNickname_RaisesSameNickname(string nickname)
    {
        _notificationCallback.ChatMessageReceived += HandleChatMessageReceived;
        ChatMessageNotification notification = CreateChatMessageNotification(nickname, MessageText);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(nickname, _chatMessage?.Message.Author.Nickname);
    }

    [Theory]
    [InlineData("Good game, well played!")]
    [InlineData("¿Otra partida? ¡Qué peón, Ñandú!")]
    public void ReceiveNotification_EnglishOrSpanishChatText_RaisesSameText(string text)
    {
        _notificationCallback.ChatMessageReceived += HandleChatMessageReceived;
        ChatMessageNotification notification = CreateChatMessageNotification(FirstNickname, text);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(text, _chatMessage?.Message.Text);
    }

    [Fact]
    public void ReceiveNotification_MatchChatMessage_RaisesMatchId()
    {
        _notificationCallback.MatchChatMessageReceived += HandleMatchChatMessageReceived;
        var notification = new MatchChatMessageNotification
        {
            MatchId = ChatMatchId,
            SenderNickname = FirstNickname,
            Text = MessageText,
            OccurredAt = _sentAt,
        };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(ChatMatchId, _matchChatMessage?.MatchId);
    }

    [Fact]
    public void ReceiveNotification_ParticipationEnded_RaisesDepartingTurnOrder()
    {
        _notificationCallback.ParticipationEnded += HandleParticipationEnded;
        var notification = new ParticipationEndedNotification
        {
            MatchId = AbandonedMatchId,
            EndReason = ContractMatchEndReason.Abandonment,
            DepartingTurnOrder = Match.SecondTurnOrder,
            OccurredAt = _sentAt,
        };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(Match.SecondTurnOrder, _participationEnded?.DepartingTurnOrder);
    }

    [Fact]
    public void ReceiveNotification_MatchEnded_RaisesEndReason()
    {
        _notificationCallback.MatchEnded += HandleMatchEnded;
        var notification = new MatchEndedNotification
        {
            MatchId = AbandonedMatchId,
            EndReason = ContractMatchEndReason.Goal,
            OccurredAt = _sentAt,
        };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(EndedMatchReason.Goal, _matchEnded?.EndReason);
    }

    [Fact]
    public void ReceiveNotification_MatchEndedWithoutStandings_RaisesEmptyStandings()
    {
        _notificationCallback.MatchEnded += HandleMatchEnded;
        var notification = new MatchEndedNotification
        {
            MatchId = AbandonedMatchId,
            EndReason = ContractMatchEndReason.Goal,
            OccurredAt = _sentAt,
        };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(NoStandings, _matchEnded?.Standings.Count);
    }

    [Fact]
    public void ReceiveNotification_MatchEndedStandingStillPlaying_RaisesStillPlaying()
    {
        _notificationCallback.MatchEnded += HandleMatchEnded;
        MatchStanding[] standings = [new() { TurnOrder = Match.SecondTurnOrder }];
        var notification = new MatchEndedNotification
        {
            MatchId = AbandonedMatchId,
            EndReason = ContractMatchEndReason.Goal,
            Standings = standings,
            OccurredAt = _sentAt,
        };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(StandingResult.StillPlaying, _matchEnded?.Standings[0].Result);
    }

    [Fact]
    public void ReceiveNotification_MatchFound_RaisesMatchFormat()
    {
        _notificationCallback.MatchFound += HandleMatchFound;
        MatchFoundNotification notification = CreateMatchFoundNotification();
        var expectedFormat = new FoundMatchFormat(ClassicBoardSize, ClassicWallsPerPlayer, ClockMinutes);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedFormat, _matchFound?.Format);
    }

    [Fact]
    public void ReceiveNotification_MatchFound_RaisesBothNicknames()
    {
        _notificationCallback.MatchFound += HandleMatchFound;
        MatchFoundNotification notification = CreateMatchFoundNotification();
        string[] expectedNicknames = [FirstNickname, SecondNickname];

        _notificationCallback.ReceiveNotification(notification);

        IEnumerable<string>? nicknames = _matchFound?.Participants.Select(participant => participant.Nickname);
        Assert.Equal(expectedNicknames, nicknames);
    }

    [Fact]
    public void ReceiveNotification_MatchFound_RaisesMatchId()
    {
        _notificationCallback.MatchFound += HandleMatchFound;
        MatchFoundNotification notification = CreateMatchFoundNotification();

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(FoundMatchId, _matchFound?.MatchId);
    }

    [Fact]
    public void ReceiveNotification_PresenceRequested_RaisesServerResponseWindow()
    {
        _notificationCallback.PresenceRequested += HandlePresenceRequested;
        DateTime deadline = _sentAt.AddSeconds(ResponseSeconds);
        var notification = new PresenceRequestedNotification
        {
            OccurredAt = _sentAt,
            Deadline = deadline,
        };
        var expectedWindow = TimeSpan.FromSeconds(ResponseSeconds);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedWindow, _presenceRequested?.ResponseWindow);
    }

    [Fact]
    public void ReceiveNotification_SearchEnded_RaisesReason()
    {
        _notificationCallback.SearchEnded += HandleSearchEnded;
        var notification = new SearchEndedNotification
        {
            Reason = SearchEndedReason.PresenceExpired,
            OccurredAt = _sentAt,
        };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(SearchEndReason.PresenceExpired, _searchEnded?.Reason);
    }

    [Fact]
    public void ReceiveNotification_RoomUpdated_RaisesMembersInSeatOrder()
    {
        _notificationCallback.RoomUpdated += HandleRoomUpdated;
        RoomUpdatedNotification notification = CreateRoomUpdatedNotification();
        string[] expectedNicknames = [HostNickname, GuestNickname];

        _notificationCallback.ReceiveNotification(notification);

        IEnumerable<string>? nicknames = _roomUpdated?.Room.Members.Select(member => member.Nickname);
        Assert.Equal(expectedNicknames, nicknames);
    }

    [Fact]
    public void ReceiveNotification_RoomUpdated_RaisesRoomOptions()
    {
        _notificationCallback.RoomUpdated += HandleRoomUpdated;
        RoomUpdatedNotification notification = CreateRoomUpdatedNotification();
        var expectedOptions = new PrivateRoomOptions(PrivateRoomGameMode.Quick, RoomWallsPerPlayer, RoomClockMinutes);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedOptions, _roomUpdated?.Room.Options);
    }

    [Fact]
    public void ReceiveNotification_RoomClosed_RaisesClosedCode()
    {
        _notificationCallback.RoomClosed += HandleRoomClosed;
        var notification = new RoomClosedNotification
        {
            OccurredAt = _sentAt,
            Code = RoomCode,
            Reason = RoomClosedReason.HostLeft,
        };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(RoomCode, _roomClosed?.Code);
    }

    [Fact]
    public void ReceiveNotification_UnknownNotification_DoesNotThrow()
    {
        var notification = new UnknownNotification
        {
            OccurredAt = _sentAt,
        };
        Action receive = () => _notificationCallback.ReceiveNotification(notification);

        Exception? exception = Record.Exception(receive);

        Assert.Null(exception);
    }

    [Fact]
    public void ReceiveNotification_NullNotification_DoesNotThrow()
    {
        Action receive = () => _notificationCallback.ReceiveNotification(null);

        Exception? exception = Record.Exception(receive);

        Assert.Null(exception);
    }

    [Fact]
    public void ReceiveNotification_OutOfRangeValue_DoesNotThrow()
    {
        var notification = new SearchEndedNotification { Reason = UnknownSearchEndReason, OccurredAt = _sentAt };
        Action receive = () => _notificationCallback.ReceiveNotification(notification);

        Exception? exception = Record.Exception(receive);

        Assert.Null(exception);
    }

    [Fact]
    public void ReceiveNotification_ChatMessage_RaisesTheMessage()
    {
        _notificationCallback.ChatMessageReceived += HandleChatMessageReceived;
        ChatMessageNotification notification = CreateChatMessageNotification(FirstNickname, MessageText);
        var expectedMessage = new ChatMessage(new ChatAuthor(FirstNickname, isOwn: false), MessageText, _sentAt);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedMessage, _chatMessage?.Message);
    }

    [Fact]
    public void ReceiveNotification_NamelessChatMessage_RaisesEmptyTexts()
    {
        _notificationCallback.ChatMessageReceived += HandleChatMessageReceived;
        var notification = new ChatMessageNotification { OccurredAt = _sentAt };
        var expectedMessage = new ChatMessage(new ChatAuthor(string.Empty, isOwn: false), string.Empty, _sentAt);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedMessage, _chatMessage?.Message);
    }

    [Fact]
    public void ReceiveNotification_MatchChatMessage_RaisesTheMessage()
    {
        _notificationCallback.MatchChatMessageReceived += HandleMatchChatMessageReceived;
        var notification = new MatchChatMessageNotification
        {
            MatchId = ChatMatchId,
            SenderNickname = SecondNickname,
            Text = MessageText,
            OccurredAt = _sentAt,
        };
        var expectedMessage = new ChatMessage(new ChatAuthor(SecondNickname, isOwn: false), MessageText, _sentAt);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedMessage, _matchChatMessage?.Message);
    }

    [Fact]
    public void ReceiveNotification_PrivateMessage_RaisesTheSender()
    {
        _notificationCallback.PrivateMessageReceived += HandlePrivateMessageReceived;
        PrivateMessageNotification notification = CreatePrivateMessageNotification();

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(new PlayerTag(FirstNickname, SenderFriendCode), _privateMessage?.Sender);
    }

    [Fact]
    public void ReceiveNotification_PrivateMessage_RaisesTheMessage()
    {
        _notificationCallback.PrivateMessageReceived += HandlePrivateMessageReceived;
        PrivateMessageNotification notification = CreatePrivateMessageNotification();

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(new PrivateMessage(MessageText, _sentAt, isOwn: false), _privateMessage?.Message);
    }

    [Fact]
    public void ReceiveNotification_EmptyPrivateMessage_RaisesEmptyText()
    {
        _notificationCallback.PrivateMessageReceived += HandlePrivateMessageReceived;
        var notification = new PrivateMessageNotification { OccurredAt = _sentAt };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(string.Empty, _privateMessage?.Message.Text);
    }

    [Fact]
    public void ReceiveNotification_FriendPresence_RaisesTheFriend()
    {
        _notificationCallback.FriendPresenceChanged += HandleFriendPresenceChanged;
        FriendPresenceNotification notification = CreateFriendPresenceNotification();
        notification.LastSeenAt = _sentAt;
        var expectedFriend = new ListedFriend(new PlayerTag(FirstNickname, FriendCode), FriendPresence.Connected, _sentAt);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedFriend, _friendPresence?.Friend);
    }

    [Fact]
    public void ReceiveNotification_FriendPresence_RaisesWhenItChanged()
    {
        _notificationCallback.FriendPresenceChanged += HandleFriendPresenceChanged;
        FriendPresenceNotification notification = CreateFriendPresenceNotification();

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(_sentAt, _friendPresence?.OccurredAt);
    }

    [Fact]
    public void ReceiveNotification_FriendRequest_RaisesTheRequest()
    {
        _notificationCallback.FriendRequestReceived += HandleFriendRequestReceived;
        DateTime expiresAt = _sentAt.AddDays(RequestDays);
        var notification = new FriendRequestNotification
        {
            RequesterNickname = FirstNickname,
            RequesterFriendCode = FriendCode,
            ExpiresAt = expiresAt,
            OccurredAt = _sentAt,
        };
        var expectedRequest = new PendingFriendRequest(new PlayerTag(FirstNickname, FriendCode), _sentAt, expiresAt);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedRequest, _friendRequest?.Request);
    }

    [Fact]
    public void ReceiveNotification_FriendshipStarted_RaisesTheFriend()
    {
        _notificationCallback.FriendshipStarted += HandleFriendshipStarted;
        var notification = new FriendshipStartedNotification
        {
            FriendNickname = FirstNickname,
            FriendCode = FriendCode,
            OccurredAt = _sentAt,
        };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(new PlayerTag(FirstNickname, FriendCode), _friendshipStarted?.Friend);
    }

    [Fact]
    public void ReceiveNotification_NamelessFriendship_RaisesEmptyTag()
    {
        _notificationCallback.FriendshipStarted += HandleFriendshipStarted;
        var notification = new FriendshipStartedNotification { OccurredAt = _sentAt };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(new PlayerTag(string.Empty, string.Empty), _friendshipStarted?.Friend);
    }

    [Fact]
    public void ReceiveNotification_PawnMoved_RaisesTheMove()
    {
        _notificationCallback.PawnMoved += HandlePawnMoved;
        var notification = new PawnMovedNotification
        {
            MatchId = FoundMatchId,
            MoverNickname = SecondNickname,
            ToSquare = TargetSquare,
            NextTurnOrder = FirstTurnOrder,
            NextMoveNumber = ThirdMoveNumber,
            RemainingClockMilliseconds = RemainingClockMilliseconds,
            OccurredAt = _sentAt,
        };
        PawnMoveSummary expectedMove = (
            FoundMatchId,
            SecondNickname,
            TargetSquare,
            FirstTurnOrder,
            ThirdMoveNumber,
            RemainingClockMilliseconds);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedMove, SummarizePawnMove());
    }

    [Fact]
    public void ReceiveNotification_NamelessPawnMove_RaisesEmptyTexts()
    {
        _notificationCallback.PawnMoved += HandlePawnMoved;
        var notification = new PawnMovedNotification { OccurredAt = _sentAt };
        TextsSummary expectedTexts = (string.Empty, string.Empty);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedTexts, (_pawnMoved?.MoverNickname, _pawnMoved?.ToSquare));
    }

    [Fact]
    public void ReceiveNotification_WallPlaced_RaisesThePlacement()
    {
        _notificationCallback.WallPlaced += HandleWallPlaced;
        WallPlacedNotification notification = CreateWallPlacedNotification();
        WallSummary expectedWall = (
            FoundMatchId,
            SecondNickname,
            WallGroove,
            PlacedWallOrientation.Vertical,
            RemainingWalls);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedWall, SummarizeWall());
    }

    [Fact]
    public void ReceiveNotification_WallPlaced_RaisesTheNextTurn()
    {
        _notificationCallback.WallPlaced += HandleWallPlaced;
        WallPlacedNotification notification = CreateWallPlacedNotification();
        NextTurnSummary expectedTurn = (FirstTurnOrder, ThirdMoveNumber, RemainingClockMilliseconds);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedTurn, (_wallPlaced?.NextTurnOrder, _wallPlaced?.NextMoveNumber, _wallPlaced?.RemainingClockMilliseconds));
    }

    [Fact]
    public void ReceiveNotification_NamelessWall_RaisesEmptyTexts()
    {
        _notificationCallback.WallPlaced += HandleWallPlaced;
        var notification = new WallPlacedNotification { OccurredAt = _sentAt };
        TextsSummary expectedTexts = (string.Empty, string.Empty);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedTexts, (_wallPlaced?.PlacerNickname, _wallPlaced?.Groove));
    }

    [Fact]
    public void ReceiveNotification_UnknownWallOrientation_RaisesNothing()
    {
        _notificationCallback.WallPlaced += HandleWallPlaced;
        WallPlacedNotification notification = CreateWallPlacedNotification();
        notification.Orientation = UnknownOrientation;

        _notificationCallback.ReceiveNotification(notification);

        Assert.Null(_wallPlaced);
    }

    [Fact]
    public void ReceiveNotification_OpponentDisconnected_RaisesTheOpponent()
    {
        _notificationCallback.OpponentDisconnected += HandleOpponentConnection;
        var notification = new OpponentDisconnectedNotification
        {
            MatchId = FoundMatchId,
            TurnOrder = SecondTurnOrder,
            OccurredAt = _sentAt,
        };
        SeatSummary expectedOpponent = (FoundMatchId, SecondTurnOrder);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedOpponent, (_opponentConnection?.MatchId, _opponentConnection?.TurnOrder));
    }

    [Fact]
    public void ReceiveNotification_OpponentReconnected_RaisesTheOpponent()
    {
        _notificationCallback.OpponentReconnected += HandleOpponentConnection;
        var notification = new OpponentReconnectedNotification
        {
            MatchId = FoundMatchId,
            TurnOrder = SecondTurnOrder,
            OccurredAt = _sentAt,
        };
        SeatSummary expectedOpponent = (FoundMatchId, SecondTurnOrder);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedOpponent, (_opponentConnection?.MatchId, _opponentConnection?.TurnOrder));
    }

    [Fact]
    public void ReceiveNotification_MatchTakenOver_RaisesTheTakeover()
    {
        _notificationCallback.MatchTakenOver += HandleMatchTakenOver;
        var notification = new MatchTakenOverNotification { OccurredAt = _sentAt };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Same(EventArgs.Empty, _matchTakenOver);
    }

    [Fact]
    public void ReceiveNotification_DrawOffered_RaisesTheOffer()
    {
        _notificationCallback.DrawOffered += HandleDraw;
        var notification = new DrawOfferedNotification
        {
            MatchId = FoundMatchId,
            OffererTurnOrder = SecondTurnOrder,
            OccurredAt = _sentAt,
        };
        SeatSummary expectedOffer = (FoundMatchId, SecondTurnOrder);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedOffer, (_draw?.MatchId, _draw?.OffererTurnOrder));
    }

    [Fact]
    public void ReceiveNotification_DrawRejected_RaisesTheMatchWithoutOfferer()
    {
        _notificationCallback.DrawRejected += HandleDraw;
        var notification = new DrawRejectedNotification { MatchId = FoundMatchId, OccurredAt = _sentAt };
        SeatSummary expectedDraw = (FoundMatchId, NoOffererTurnOrder);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedDraw, (_draw?.MatchId, _draw?.OffererTurnOrder));
    }

    [Fact]
    public void ReceiveNotification_DrawOfferExpired_RaisesTheMatchWithoutOfferer()
    {
        _notificationCallback.DrawOfferExpired += HandleDraw;
        var notification = new DrawOfferExpiredNotification { MatchId = FoundMatchId, OccurredAt = _sentAt };
        SeatSummary expectedDraw = (FoundMatchId, NoOffererTurnOrder);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedDraw, (_draw?.MatchId, _draw?.OffererTurnOrder));
    }

    [Theory]
    [InlineData(SearchEndedReason.Cancelled, SearchEndReason.Cancelled)]
    [InlineData(SearchEndedReason.PresenceExpired, SearchEndReason.PresenceExpired)]
    [InlineData(SearchEndedReason.MatchCreationFailed, SearchEndReason.MatchCreationFailed)]
    public void ReceiveNotification_AnySearchEndReason_RaisesSameReason(SearchEndedReason reason, SearchEndReason expected)
    {
        _notificationCallback.SearchEnded += HandleSearchEnded;
        var notification = new SearchEndedNotification { Reason = reason, OccurredAt = _sentAt };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expected, _searchEnded?.Reason);
    }

    [Fact]
    public void ReceiveNotification_UnknownSearchEndReason_RaisesNothing()
    {
        _notificationCallback.SearchEnded += HandleSearchEnded;
        var notification = new SearchEndedNotification { Reason = UnknownSearchEndReason, OccurredAt = _sentAt };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Null(_searchEnded);
    }

    [Fact]
    public void ReceiveNotification_MatchFound_RaisesTheFirstParticipant()
    {
        _notificationCallback.MatchFound += HandleMatchFound;
        MatchFoundNotification notification = CreateMatchFoundNotification();
        var expectedParticipant = new FoundMatchParticipant(FirstNickname, FirstEloRating, FirstTurnOrder);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedParticipant, _matchFound?.Participants[0]);
    }

    [Fact]
    public void ReceiveNotification_ParticipantWithPhoto_RaisesSameAvatar()
    {
        _notificationCallback.MatchFound += HandleMatchFound;
        var participant = new MatchFoundParticipant { Nickname = FirstNickname, IconId = ParticipantIconId, PhotoId = ParticipantPhotoId };
        var notification = new MatchFoundNotification { Participants = [participant], OccurredAt = _sentAt };
        var expectedAvatar = new PlayerAvatar(ParticipantIconId, ParticipantPhotoId);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedAvatar, _matchFound?.Participants[0].Avatar);
    }

    [Fact]
    public void ReceiveNotification_NamelessParticipant_RaisesEmptyNickname()
    {
        _notificationCallback.MatchFound += HandleMatchFound;
        var notification = new MatchFoundNotification { Participants = [new MatchFoundParticipant()], OccurredAt = _sentAt };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(string.Empty, _matchFound?.Participants[0].Nickname);
    }

    [Fact]
    public void ReceiveNotification_MatchFoundWithoutParticipants_RaisesNoParticipants()
    {
        _notificationCallback.MatchFound += HandleMatchFound;
        var notification = new MatchFoundNotification { OccurredAt = _sentAt };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(NoParticipants, _matchFound?.Participants.Count);
    }

    [Fact]
    public void ReceiveNotification_RoomUpdatedWithoutRoom_RaisesNothing()
    {
        _notificationCallback.RoomUpdated += HandleRoomUpdated;
        var notification = new RoomUpdatedNotification { OccurredAt = _sentAt };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Null(_roomUpdated);
    }

    [Fact]
    public void ReceiveNotification_RoomClosed_RaisesClosedReason()
    {
        _notificationCallback.RoomClosed += HandleRoomClosed;
        var notification = new RoomClosedNotification
        {
            OccurredAt = _sentAt,
            Code = RoomCode,
            Reason = RoomClosedReason.Kicked,
        };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(RoomCloseReason.Kicked, _roomClosed?.Reason);
    }

    [Fact]
    public void ReceiveNotification_NamelessRoomClosed_RaisesEmptyCode()
    {
        _notificationCallback.RoomClosed += HandleRoomClosed;
        var notification = new RoomClosedNotification { OccurredAt = _sentAt, Reason = RoomClosedReason.HostLeft };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(string.Empty, _roomClosed?.Code);
    }

    [Fact]
    public void ReceiveNotification_RoomInvitation_RaisesTheInvitation()
    {
        _notificationCallback.RoomInvitationReceived += HandleRoomInvitationReceived;
        var notification = new RoomInvitationNotification
        {
            HostNickname = HostNickname,
            Options = new RoomOptions
            {
                GameMode = RoomGameMode.Quick,
                WallsPerPlayer = RoomWallsPerPlayer,
                ClockMinutes = RoomClockMinutes,
            },
            RemainingSeconds = InvitationSeconds,
            OccurredAt = _sentAt,
        };
        InvitationSummary expectedInvitation = (
            HostNickname,
            new PrivateRoomOptions(PrivateRoomGameMode.Quick, RoomWallsPerPlayer, RoomClockMinutes),
            TimeSpan.FromSeconds(InvitationSeconds));

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedInvitation, SummarizeInvitation());
    }

    [Fact]
    public void ReceiveNotification_EmptyRoomInvitation_RaisesDefaults()
    {
        _notificationCallback.RoomInvitationReceived += HandleRoomInvitationReceived;
        var notification = new RoomInvitationNotification { OccurredAt = _sentAt };
        InvitationSummary expectedInvitation = (
            string.Empty,
            new PrivateRoomOptions(PrivateRoomGameMode.Classic, default, default),
            TimeSpan.Zero);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedInvitation, SummarizeInvitation());
    }

    [Fact]
    public void ReceiveNotification_RoomInvitationEnded_RaisesTheEnding()
    {
        _notificationCallback.RoomInvitationEnded += HandleRoomInvitationEnded;
        var notification = new RoomInvitationEndedNotification
        {
            HostNickname = HostNickname,
            InviteeNickname = GuestNickname,
            Reason = RoomInvitationEndReason.Expired,
            OccurredAt = _sentAt,
        };
        InvitationEndingSummary expectedEnding = (HostNickname, GuestNickname, InvitationEndReason.Expired);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedEnding, SummarizeInvitationEnding());
    }

    [Theory]
    [InlineData(RoomInvitationEndReason.Declined, InvitationEndReason.Declined)]
    [InlineData(RoomInvitationEndReason.Expired, InvitationEndReason.Expired)]
    [InlineData(RoomInvitationEndReason.Withdrawn, InvitationEndReason.Withdrawn)]
    public void ReceiveNotification_AnyInvitationEndReason_RaisesSameReason(
        RoomInvitationEndReason reason,
        InvitationEndReason expected)
    {
        _notificationCallback.RoomInvitationEnded += HandleRoomInvitationEnded;
        var notification = new RoomInvitationEndedNotification { Reason = reason, OccurredAt = _sentAt };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expected, _roomInvitationEnded?.Reason);
    }

    [Fact]
    public void ReceiveNotification_UnknownInvitationEndReason_RaisesNothing()
    {
        _notificationCallback.RoomInvitationEnded += HandleRoomInvitationEnded;
        var notification = new RoomInvitationEndedNotification { Reason = UnknownInvitationEndReason, OccurredAt = _sentAt };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Null(_roomInvitationEnded);
    }

    [Fact]
    public void ReceiveNotification_NamelessRoomInvitationEnded_RaisesEmptyNicknames()
    {
        _notificationCallback.RoomInvitationEnded += HandleRoomInvitationEnded;
        var notification = new RoomInvitationEndedNotification { OccurredAt = _sentAt };
        TextsSummary expectedNicknames = (string.Empty, string.Empty);

        _notificationCallback.ReceiveNotification(notification);

        Assert.Equal(expectedNicknames, (_roomInvitationEnded?.HostNickname, _roomInvitationEnded?.InviteeNickname));
    }

    [Fact]
    public void ReceiveNotification_UnknownSanctionScope_RaisesNothing()
    {
        _notificationCallback.SanctionApplied += HandleSanctionApplied;
        var notification = new SanctionAppliedNotification
        {
            Scope = UnknownSanctionScope,
            EndsAt = _sentAt,
            OccurredAt = _sentAt,
        };

        _notificationCallback.ReceiveNotification(notification);

        Assert.Null(_sanctionApplied);
    }

    private void HandleFriendRequestReceived(object? sender, FriendRequestReceivedEventArgs e)
    {
        _friendRequest = e;
    }

    private void HandleFriendshipStarted(object? sender, FriendshipStartedEventArgs e)
    {
        _friendshipStarted = e;
    }

    private void HandleFriendPresenceChanged(object? sender, FriendPresenceChangedEventArgs e)
    {
        _friendPresence = e;
    }

    private static FriendPresenceNotification CreateFriendPresenceNotification()
    {
        return new FriendPresenceNotification
        {
            FriendNickname = FirstNickname,
            FriendCode = FriendCode,
            Presence = PresenceState.Connected,
            OccurredAt = _sentAt,
        };
    }

    private void HandlePrivateMessageReceived(object? sender, PrivateMessageReceivedEventArgs e)
    {
        _privateMessage = e;
    }

    private void HandleChatMessageReceived(object? sender, ChatMessageReceivedEventArgs e)
    {
        _chatMessage = e;
    }

    private static ChatMessageNotification CreateChatMessageNotification(string senderNickname, string text)
    {
        return new ChatMessageNotification
        {
            SenderNickname = senderNickname,
            Text = text,
            OccurredAt = _sentAt,
        };
    }

    private void HandleMatchChatMessageReceived(object? sender, MatchChatMessageReceivedEventArgs e)
    {
        _matchChatMessage = e;
    }

    private void HandleParticipationEnded(object? sender, ParticipationEndedEventArgs e)
    {
        _participationEnded = e;
    }

    private void HandleMatchEnded(object? sender, MatchEndedEventArgs e)
    {
        _matchEnded = e;
    }

    private void HandleMatchFound(object? sender, MatchFoundEventArgs e)
    {
        _matchFound = e;
    }

    private static MatchFoundNotification CreateMatchFoundNotification()
    {
        var firstParticipant = new MatchFoundParticipant
        {
            Nickname = FirstNickname,
            EloRating = FirstEloRating,
            TurnOrder = FirstTurnOrder,
        };
        var secondParticipant = new MatchFoundParticipant
        {
            Nickname = SecondNickname,
            EloRating = SecondEloRating,
            TurnOrder = SecondTurnOrder,
        };
        MatchFoundParticipant[] participants = [firstParticipant, secondParticipant];
        return new MatchFoundNotification
        {
            MatchId = FoundMatchId,
            BoardSize = ClassicBoardSize,
            WallsPerPlayer = ClassicWallsPerPlayer,
            ClockMinutes = ClockMinutes,
            Participants = participants,
            OccurredAt = _sentAt,
        };
    }

    private void HandlePresenceRequested(object? sender, PresenceRequestedEventArgs e)
    {
        _presenceRequested = e;
    }

    private void HandleSearchEnded(object? sender, SearchEndedEventArgs e)
    {
        _searchEnded = e;
    }

    private void HandleRoomUpdated(object? sender, RoomUpdatedEventArgs e)
    {
        _roomUpdated = e;
    }

    private static RoomUpdatedNotification CreateRoomUpdatedNotification()
    {
        var guest = new RoomMemberState
        {
            Nickname = GuestNickname,
            SeatIndex = SecondSeatIndex,
        };
        var host = new RoomMemberState
        {
            Nickname = HostNickname,
            SeatIndex = FirstSeatIndex,
            IsReady = true,
            IsHost = true,
        };
        var options = new RoomOptions
        {
            GameMode = RoomGameMode.Quick,
            WallsPerPlayer = RoomWallsPerPlayer,
            ClockMinutes = RoomClockMinutes,
        };
        RoomMemberState[] members = [guest, host];
        var room = new RoomState
        {
            Code = RoomCode,
            SeatCount = TwoSeats,
            Options = options,
            Members = members,
        };
        return new RoomUpdatedNotification
        {
            OccurredAt = _sentAt,
            Room = room,
        };
    }

    private void HandleRoomClosed(object? sender, RoomClosedEventArgs e)
    {
        _roomClosed = e;
    }

    private void HandleSanctionApplied(object? sender, SanctionAppliedEventArgs e)
    {
        _sanctionApplied = e;
    }

    private static PrivateMessageNotification CreatePrivateMessageNotification()
    {
        return new PrivateMessageNotification
        {
            SenderNickname = FirstNickname,
            SenderFriendCode = SenderFriendCode,
            Text = MessageText,
            OccurredAt = _sentAt,
        };
    }

    private static WallPlacedNotification CreateWallPlacedNotification()
    {
        return new WallPlacedNotification
        {
            MatchId = FoundMatchId,
            PlacerNickname = SecondNickname,
            Groove = WallGroove,
            Orientation = ContractWallOrientation.Vertical,
            RemainingWalls = RemainingWalls,
            NextTurnOrder = FirstTurnOrder,
            NextMoveNumber = ThirdMoveNumber,
            RemainingClockMilliseconds = RemainingClockMilliseconds,
            OccurredAt = _sentAt,
        };
    }

    private PawnMoveSummary SummarizePawnMove()
    {
        PawnMovedEventArgs? move = _pawnMoved;
        return (
            move?.MatchId,
            move?.MoverNickname,
            move?.ToSquare,
            move?.NextTurnOrder,
            move?.NextMoveNumber,
            move?.RemainingClockMilliseconds);
    }

    private WallSummary SummarizeWall()
    {
        WallPlacedEventArgs? wall = _wallPlaced;
        return (wall?.MatchId, wall?.PlacerNickname, wall?.Groove, wall?.Orientation, wall?.RemainingWalls);
    }

    private InvitationSummary SummarizeInvitation()
    {
        RoomInvitationReceivedEventArgs? invitation = _roomInvitation;
        return (invitation?.HostNickname, invitation?.Options, invitation?.RemainingTime);
    }

    private InvitationEndingSummary SummarizeInvitationEnding()
    {
        RoomInvitationEndedEventArgs? ending = _roomInvitationEnded;
        return (ending?.HostNickname, ending?.InviteeNickname, ending?.Reason);
    }

    private void HandlePawnMoved(object? sender, PawnMovedEventArgs e)
    {
        _pawnMoved = e;
    }

    private void HandleWallPlaced(object? sender, WallPlacedEventArgs e)
    {
        _wallPlaced = e;
    }

    private void HandleOpponentConnection(object? sender, OpponentConnectionEventArgs e)
    {
        _opponentConnection = e;
    }

    private void HandleMatchTakenOver(object? sender, EventArgs e)
    {
        _matchTakenOver = e;
    }

    private void HandleDraw(object? sender, DrawEventArgs e)
    {
        _draw = e;
    }

    private void HandleRoomInvitationReceived(object? sender, RoomInvitationReceivedEventArgs e)
    {
        _roomInvitation = e;
    }

    private void HandleRoomInvitationEnded(object? sender, RoomInvitationEndedEventArgs e)
    {
        _roomInvitationEnded = e;
    }

    private sealed class UnknownNotification : Notification;
}
