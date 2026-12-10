using System;
using System.Linq;
using Bastion.Contracts.Rooms;
using Bastion.Contracts.Sessions;
using Bastion.Domain.Common;
using Bastion.Domain.GameModes;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Rooms;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using Xunit;
using InviteeSummary = (string? Nickname, int RemainingSeconds);
using MemberSummary = (string? Nickname, int SeatIndex, bool IsReady, bool IsHost);
using RoomSummary = (string? Code, Bastion.Contracts.Rooms.RoomGameMode GameMode, byte WallsPerPlayer, byte ClockMinutes, int SeatCount);

namespace Bastion.Server.Host.Tests.Rooms;

public sealed class TestRoomService
{
    private const string SessionToken = "open-session-token";
    private const string RoomCode = "K7Q2MX";
    private const string HostNickname = "marta_muros";
    private const string ReadyNickname = "pedro_paredes";
    private const string WaitingNickname = "ana_vallas";
    private const string FirstInviteeNickname = "lucia_torres";
    private const string SecondInviteeNickname = "tomas_peones";
    private const int RoomId = 31;
    private const int HostAccountId = 4;
    private const int ReadyAccountId = 5;
    private const int WaitingAccountId = 6;
    private const int FirstInviteeAccountId = 7;
    private const int SecondInviteeAccountId = 8;
    private const int FirstSeat = 0;
    private const int SecondSeat = 1;
    private const int ThirdSeat = 2;
    private const byte RequestedWalls = 8;
    private const byte RequestedClockMinutes = 5;
    private const byte RoomWalls = 5;
    private const byte RoomClockMinutes = 10;
    private const byte TwoSeats = 2;
    private const int FourSeats = 4;
    private const double SecondsSinceFirstInvitation = 20.5;
    private const int FirstInviteeRemainingSeconds = 40;
    private const int SecondsSinceSecondInvitation = 75;
    private const int NoRemainingSeconds = 0;
    private const double RetryDelaySeconds = 29.3;
    private const int RoundedRetrySeconds = 30;
    private const int NoCalls = 0;
    private const int OneCall = 1;
    private const RoomGameMode UnknownGameMode = (RoomGameMode)99;
    private const GameModeCode UnknownGameModeCode = (GameModeCode)99;
    private const RoomRejection UnknownRejection = (RoomRejection)99;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly RoomOptions _options = new()
    {
        GameMode = RoomGameMode.Classic,
        WallsPerPlayer = RequestedWalls,
        ClockMinutes = RequestedClockMinutes,
    };

    private static readonly RequestedRoomSettings _requestedSettings = new(
        GameModeCode.Classic,
        RequestedWalls,
        RequestedClockMinutes);

    private readonly FakePrivateRoomService _privateRoomService = new();
    private readonly RoomService _roomService;

    public TestRoomService()
    {
        var clock = new FixedTimeProvider(_now);
        _roomService = new RoomService(_privateRoomService, clock);
    }

    public static TheoryData<RoomGameMode, GameModeCode> RequestedGameModes => new()
    {
        { RoomGameMode.Classic, GameModeCode.Classic },
        { RoomGameMode.FourPlayers, GameModeCode.FourPlayers },
        { RoomGameMode.Quick, GameModeCode.Quick },
    };

    public static TheoryData<GameModeCode, RoomGameMode> StoredGameModes => new()
    {
        { GameModeCode.Classic, RoomGameMode.Classic },
        { GameModeCode.FourPlayers, RoomGameMode.FourPlayers },
        { GameModeCode.Quick, RoomGameMode.Quick },
    };

    public static TheoryData<RoomRejection, RoomRejectionReason> Rejections => new()
    {
        { RoomRejection.NotificationsUnavailable, RoomRejectionReason.NotificationsUnavailable },
        { RoomRejection.UnfinishedMatch, RoomRejectionReason.UnfinishedMatch },
        { RoomRejection.SearchingMatch, RoomRejectionReason.SearchingMatch },
        { RoomRejection.InRoom, RoomRejectionReason.InRoom },
        { RoomRejection.InvalidSettings, RoomRejectionReason.InvalidOptions },
        { RoomRejection.RoomNotFound, RoomRejectionReason.RoomNotFound },
        { RoomRejection.RoomFull, RoomRejectionReason.RoomFull },
        { RoomRejection.Kicked, RoomRejectionReason.Kicked },
        { RoomRejection.TooManyAttempts, RoomRejectionReason.TooManyAttempts },
        { RoomRejection.TooManyPlayers, RoomRejectionReason.TooManyPlayers },
        { RoomRejection.NotInRoom, RoomRejectionReason.NotInRoom },
        { RoomRejection.NotHost, RoomRejectionReason.NotHost },
        { RoomRejection.NotReadyToStart, RoomRejectionReason.NotReadyToStart },
        { RoomRejection.MatchStarted, RoomRejectionReason.MatchStarted },
        { RoomRejection.HostNotKickable, RoomRejectionReason.HostNotKickable },
    };

    [Theory]
    [MemberData(nameof(RequestedGameModes))]
    public void CreateRoom_GameMode_AsksForItsGameModeCode(RoomGameMode gameMode, GameModeCode expectedCode)
    {
        var options = new RoomOptions { GameMode = gameMode, WallsPerPlayer = RequestedWalls, ClockMinutes = RequestedClockMinutes };

        _roomService.CreateRoom(SessionToken, options);

        Assert.Equal(expectedCode, _privateRoomService.ReceivedSettings.GameMode);
    }

    [Fact]
    public void CreateRoom_Options_CreatesWithSameTokenSettingsAndClockTime()
    {
        _roomService.CreateRoom(SessionToken, _options);

        Assert.Equal((SessionToken, _requestedSettings, _now, OneCall), SummarizeSettingsRequest(_privateRoomService.CreateCallCount));
    }

    [Fact]
    public void CreateRoom_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action createRoom = () => _roomService.CreateRoom(null, _options);

        Assert.Throws<FaultException<InvalidSessionFault>>(createRoom);
    }

    [Fact]
    public void CreateRoom_NullOptions_ThrowsInvalidOptionsRejection()
    {
        Action createRoom = () => _roomService.CreateRoom(SessionToken, null);

        Assert.Equal(RoomRejectionReason.InvalidOptions, RecordRejectionReason(createRoom));
    }

    [Fact]
    public void CreateRoom_UnknownGameMode_ThrowsInvalidOptionsRejection()
    {
        var options = new RoomOptions { GameMode = UnknownGameMode, WallsPerPlayer = RequestedWalls, ClockMinutes = RequestedClockMinutes };

        Action createRoom = () => _roomService.CreateRoom(SessionToken, options);

        Assert.Equal(RoomRejectionReason.InvalidOptions, RecordRejectionReason(createRoom));
    }

    [Fact]
    public void CreateRoom_InvalidSession_ThrowsInvalidSessionFault()
    {
        _privateRoomService.Failure = new InvalidSessionException();

        Action createRoom = () => _roomService.CreateRoom(SessionToken, _options);

        Assert.Throws<FaultException<InvalidSessionFault>>(createRoom);
    }

    [Fact]
    public void CreateRoom_GuestAccount_ThrowsGuestAccountRejection()
    {
        _privateRoomService.Failure = new GuestAccountException();

        Action createRoom = () => _roomService.CreateRoom(SessionToken, _options);

        Assert.Equal(RoomRejectionReason.GuestAccount, RecordRejectionReason(createRoom));
    }

    [Theory]
    [MemberData(nameof(Rejections))]
    public void CreateRoom_Rejected_ThrowsSameReason(RoomRejection rejection, RoomRejectionReason expectedReason)
    {
        _privateRoomService.Failure = new RoomRejectedException(rejection);

        Action createRoom = () => _roomService.CreateRoom(SessionToken, _options);

        Assert.Equal(expectedReason, RecordRejectionReason(createRoom));
    }

    [Fact]
    public void CreateRoom_RejectedWithRetryDelay_ThrowsRetrySecondsRoundedUp()
    {
        var retryDelay = TimeSpan.FromSeconds(RetryDelaySeconds);
        _privateRoomService.Failure = new RoomRejectedException(RoomRejection.TooManyAttempts, retryDelay);
        Action createRoom = () => _roomService.CreateRoom(SessionToken, _options);

        Exception? exception = Record.Exception(createRoom);

        var rejection = exception as FaultException<RoomRejectedFault>;
        Assert.Equal(RoundedRetrySeconds, rejection?.Detail.RetryAfterSeconds);
    }

    [Fact]
    public void CreateRoom_UnknownRejection_ThrowsArgumentOutOfRangeException()
    {
        _privateRoomService.Failure = new RoomRejectedException(UnknownRejection);

        Action createRoom = () => _roomService.CreateRoom(SessionToken, _options);

        Assert.Throws<ArgumentOutOfRangeException>(createRoom);
    }

    [Fact]
    public void CreateRoom_RoomCodeUnavailable_ThrowsUntypedFault()
    {
        _privateRoomService.Failure = new RoomCodeUnavailableException();

        Action createRoom = () => _roomService.CreateRoom(SessionToken, _options);

        Assert.Throws<FaultException>(createRoom);
    }

    [Fact]
    public void CreateRoom_RoomRepositoryFailure_ThrowsUntypedFault()
    {
        _privateRoomService.Failure = new RoomRepositoryException();

        Action createRoom = () => _roomService.CreateRoom(SessionToken, _options);

        Assert.Throws<FaultException>(createRoom);
    }

    [Fact]
    public void CreateRoom_MatchRepositoryFailure_ThrowsUntypedFault()
    {
        _privateRoomService.Failure = new MatchRepositoryException();

        Action createRoom = () => _roomService.CreateRoom(SessionToken, _options);

        Assert.Throws<FaultException>(createRoom);
    }

    [Fact]
    public void CreateRoom_DatabaseFailure_ThrowsUntypedFault()
    {
        _privateRoomService.Failure = new FakeDbException();

        Action createRoom = () => _roomService.CreateRoom(SessionToken, _options);

        Assert.Throws<FaultException>(createRoom);
    }

    [Fact]
    public void CreateRoom_DatabaseFailure_KeepsDatabaseMessageOut()
    {
        _privateRoomService.Failure = new FakeDbException();
        Action createRoom = () => _roomService.CreateRoom(SessionToken, _options);

        Exception? exception = Record.Exception(createRoom);

        Assert.DoesNotContain(FakeDbException.UnreachableDatabaseMessage, exception?.Message);
    }

    [Fact]
    public void CreateRoom_OpenedRoom_ReturnsSameCodeOptionsAndSeatCount()
    {
        _privateRoomService.RoomAnswer = CreateRoomWithMembers();
        var expectedRoom = new RoomSummary(RoomCode, RoomGameMode.FourPlayers, RoomWalls, RoomClockMinutes, FourSeats);

        RoomState room = _roomService.CreateRoom(SessionToken, _options);

        Assert.Equal(expectedRoom, SummarizeRoom(room));
    }

    [Fact]
    public void CreateRoom_OpenedRoom_ReturnsSameMembersInSeatOrder()
    {
        _privateRoomService.RoomAnswer = CreateRoomWithMembers();
        MemberSummary[] expectedMembers =
        [
            (HostNickname, FirstSeat, true, true),
            (ReadyNickname, SecondSeat, true, false),
            (WaitingNickname, ThirdSeat, false, false),
        ];

        RoomState room = _roomService.CreateRoom(SessionToken, _options);

        Assert.Equal(expectedMembers, SummarizeMembers(room));
    }

    [Fact]
    public void CreateRoom_RoomWithInvitees_ReturnsRemainingSecondsRoundedUpAndNeverNegative()
    {
        _privateRoomService.RoomAnswer = CreateRoomWithInvitees();
        InviteeSummary[] expectedInvitees =
        [
            (FirstInviteeNickname, FirstInviteeRemainingSeconds),
            (SecondInviteeNickname, NoRemainingSeconds),
        ];

        RoomState room = _roomService.CreateRoom(SessionToken, _options);

        Assert.Equal(expectedInvitees, SummarizeInvitees(room));
    }

    [Theory]
    [MemberData(nameof(StoredGameModes))]
    public void CreateRoom_StoredGameMode_ReturnsSameRoomGameMode(GameModeCode code, RoomGameMode expectedGameMode)
    {
        _privateRoomService.RoomAnswer = CreateHostOnlyRoom(code);

        RoomState room = _roomService.CreateRoom(SessionToken, _options);

        Assert.Equal(expectedGameMode, room.Options?.GameMode);
    }

    [Fact]
    public void CreateRoom_UnknownStoredGameMode_ThrowsArgumentOutOfRangeException()
    {
        _privateRoomService.RoomAnswer = CreateHostOnlyRoom(UnknownGameModeCode);

        Action createRoom = () => _roomService.CreateRoom(SessionToken, _options);

        Assert.Throws<ArgumentOutOfRangeException>(createRoom);
    }

    [Fact]
    public void JoinRoom_Code_JoinsWithSameTokenCodeAndClockTime()
    {
        _roomService.JoinRoom(SessionToken, RoomCode);

        Assert.Equal((SessionToken, RoomCode, _now, OneCall), SummarizeJoinRequest());
    }

    [Fact]
    public void JoinRoom_NullCode_JoinsWithEmptyCode()
    {
        _roomService.JoinRoom(SessionToken, null);

        Assert.Equal(string.Empty, _privateRoomService.ReceivedCode);
    }

    [Fact]
    public void JoinRoom_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action joinRoom = () => _roomService.JoinRoom(null, RoomCode);

        Assert.Throws<FaultException<InvalidSessionFault>>(joinRoom);
    }

    [Fact]
    public void JoinRoom_InvalidSession_ThrowsInvalidSessionFault()
    {
        _privateRoomService.Failure = new InvalidSessionException();

        Action joinRoom = () => _roomService.JoinRoom(SessionToken, RoomCode);

        Assert.Throws<FaultException<InvalidSessionFault>>(joinRoom);
    }

    [Fact]
    public void JoinRoom_RoomNotFound_ThrowsRoomNotFoundRejection()
    {
        _privateRoomService.Failure = new RoomRejectedException(RoomRejection.RoomNotFound);

        Action joinRoom = () => _roomService.JoinRoom(SessionToken, RoomCode);

        Assert.Equal(RoomRejectionReason.RoomNotFound, RecordRejectionReason(joinRoom));
    }

    [Fact]
    public void JoinRoom_RoomRepositoryFailure_ThrowsUntypedFault()
    {
        _privateRoomService.Failure = new RoomRepositoryException();

        Action joinRoom = () => _roomService.JoinRoom(SessionToken, RoomCode);

        Assert.Throws<FaultException>(joinRoom);
    }

    [Fact]
    public void JoinRoom_MatchRepositoryFailure_ThrowsUntypedFault()
    {
        _privateRoomService.Failure = new MatchRepositoryException();

        Action joinRoom = () => _roomService.JoinRoom(SessionToken, RoomCode);

        Assert.Throws<FaultException>(joinRoom);
    }

    [Fact]
    public void JoinRoom_JoinedRoom_ReturnsSameCodeAndInviteeTimeAtClockTime()
    {
        _privateRoomService.RoomAnswer = CreateRoomWithInvitees();

        RoomState room = _roomService.JoinRoom(SessionToken, RoomCode);

        Assert.Equal((RoomCode, FirstInviteeRemainingSeconds), SummarizeCodeAndFirstInvitee(room));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SetReady_Readiness_MarksWithSameTokenReadinessAndClockTime(bool isReady)
    {
        _roomService.SetReady(SessionToken, isReady);

        Assert.Equal((SessionToken, isReady, _now, OneCall), SummarizeReadyRequest());
    }

    [Fact]
    public void SetReady_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action setReady = () => _roomService.SetReady(null, isReady: true);

        Assert.Throws<FaultException<InvalidSessionFault>>(setReady);
    }

    [Fact]
    public void SetReady_InvalidSession_ThrowsInvalidSessionFault()
    {
        _privateRoomService.Failure = new InvalidSessionException();

        Action setReady = () => _roomService.SetReady(SessionToken, isReady: true);

        Assert.Throws<FaultException<InvalidSessionFault>>(setReady);
    }

    [Fact]
    public void SetReady_NotInRoom_ThrowsNotInRoomRejection()
    {
        _privateRoomService.Failure = new RoomRejectedException(RoomRejection.NotInRoom);

        Action setReady = () => _roomService.SetReady(SessionToken, isReady: true);

        Assert.Equal(RoomRejectionReason.NotInRoom, RecordRejectionReason(setReady));
    }

    [Fact]
    public void SetReady_UpdatedRoom_ReturnsSameCodeAndInviteeTimeAtClockTime()
    {
        _privateRoomService.RoomAnswer = CreateRoomWithInvitees();

        RoomState room = _roomService.SetReady(SessionToken, isReady: true);

        Assert.Equal((RoomCode, FirstInviteeRemainingSeconds), SummarizeCodeAndFirstInvitee(room));
    }

    [Fact]
    public void ChangeOptions_Options_ChangesWithSameTokenSettingsAndClockTime()
    {
        _roomService.ChangeOptions(SessionToken, _options);

        Assert.Equal((SessionToken, _requestedSettings, _now, OneCall), SummarizeSettingsRequest(_privateRoomService.ChangeSettingsCallCount));
    }

    [Fact]
    public void ChangeOptions_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action changeOptions = () => _roomService.ChangeOptions(null, _options);

        Assert.Throws<FaultException<InvalidSessionFault>>(changeOptions);
    }

    [Fact]
    public void ChangeOptions_NullOptions_ThrowsInvalidOptionsRejection()
    {
        Action changeOptions = () => _roomService.ChangeOptions(SessionToken, null);

        Assert.Equal(RoomRejectionReason.InvalidOptions, RecordRejectionReason(changeOptions));
    }

    [Fact]
    public void ChangeOptions_UnknownGameMode_ThrowsInvalidOptionsRejection()
    {
        var options = new RoomOptions { GameMode = UnknownGameMode, WallsPerPlayer = RequestedWalls, ClockMinutes = RequestedClockMinutes };

        Action changeOptions = () => _roomService.ChangeOptions(SessionToken, options);

        Assert.Equal(RoomRejectionReason.InvalidOptions, RecordRejectionReason(changeOptions));
    }

    [Fact]
    public void ChangeOptions_InvalidSession_ThrowsInvalidSessionFault()
    {
        _privateRoomService.Failure = new InvalidSessionException();

        Action changeOptions = () => _roomService.ChangeOptions(SessionToken, _options);

        Assert.Throws<FaultException<InvalidSessionFault>>(changeOptions);
    }

    [Fact]
    public void ChangeOptions_NotHost_ThrowsNotHostRejection()
    {
        _privateRoomService.Failure = new RoomRejectedException(RoomRejection.NotHost);

        Action changeOptions = () => _roomService.ChangeOptions(SessionToken, _options);

        Assert.Equal(RoomRejectionReason.NotHost, RecordRejectionReason(changeOptions));
    }

    [Fact]
    public void ChangeOptions_RoomRepositoryFailure_ThrowsUntypedFault()
    {
        _privateRoomService.Failure = new RoomRepositoryException();

        Action changeOptions = () => _roomService.ChangeOptions(SessionToken, _options);

        Assert.Throws<FaultException>(changeOptions);
    }

    [Fact]
    public void ChangeOptions_MatchRepositoryFailure_ThrowsUntypedFault()
    {
        _privateRoomService.Failure = new MatchRepositoryException();

        Action changeOptions = () => _roomService.ChangeOptions(SessionToken, _options);

        Assert.Throws<FaultException>(changeOptions);
    }

    [Fact]
    public void ChangeOptions_UpdatedRoom_ReturnsSameCodeAndInviteeTimeAtClockTime()
    {
        _privateRoomService.RoomAnswer = CreateRoomWithInvitees();

        RoomState room = _roomService.ChangeOptions(SessionToken, _options);

        Assert.Equal((RoomCode, FirstInviteeRemainingSeconds), SummarizeCodeAndFirstInvitee(room));
    }

    [Fact]
    public void StartMatch_SessionToken_StartsWithSameTokenAndClockTime()
    {
        _roomService.StartMatch(SessionToken);

        Assert.Equal((SessionToken, _now, OneCall), SummarizeTokenRequest(_privateRoomService.StartCallCount));
    }

    [Fact]
    public void StartMatch_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action startMatch = () => _roomService.StartMatch(null);

        Assert.Throws<FaultException<InvalidSessionFault>>(startMatch);
    }

    [Fact]
    public void StartMatch_InvalidSession_ThrowsInvalidSessionFault()
    {
        _privateRoomService.Failure = new InvalidSessionException();

        Action startMatch = () => _roomService.StartMatch(SessionToken);

        Assert.Throws<FaultException<InvalidSessionFault>>(startMatch);
    }

    [Fact]
    public void StartMatch_NotReadyToStart_ThrowsNotReadyToStartRejection()
    {
        _privateRoomService.Failure = new RoomRejectedException(RoomRejection.NotReadyToStart);

        Action startMatch = () => _roomService.StartMatch(SessionToken);

        Assert.Equal(RoomRejectionReason.NotReadyToStart, RecordRejectionReason(startMatch));
    }

    [Fact]
    public void StartMatch_RoomRepositoryFailure_ThrowsUntypedFault()
    {
        _privateRoomService.Failure = new RoomRepositoryException();

        Action startMatch = () => _roomService.StartMatch(SessionToken);

        Assert.Throws<FaultException>(startMatch);
    }

    [Fact]
    public void StartMatch_MatchRepositoryFailure_ThrowsUntypedFault()
    {
        _privateRoomService.Failure = new MatchRepositoryException();

        Action startMatch = () => _roomService.StartMatch(SessionToken);

        Assert.Throws<FaultException>(startMatch);
    }

    [Fact]
    public void KickPlayer_Nickname_KicksWithSameTokenNicknameAndClockTime()
    {
        _roomService.KickPlayer(SessionToken, WaitingNickname);

        Assert.Equal((SessionToken, WaitingNickname, _now, OneCall), SummarizeKickRequest());
    }

    [Fact]
    public void KickPlayer_NullNickname_KicksWithEmptyNickname()
    {
        _roomService.KickPlayer(SessionToken, null);

        Assert.Equal(string.Empty, _privateRoomService.ReceivedNickname);
    }

    [Fact]
    public void KickPlayer_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action kickPlayer = () => _roomService.KickPlayer(null, WaitingNickname);

        Assert.Throws<FaultException<InvalidSessionFault>>(kickPlayer);
    }

    [Fact]
    public void KickPlayer_InvalidSession_ThrowsInvalidSessionFault()
    {
        _privateRoomService.Failure = new InvalidSessionException();

        Action kickPlayer = () => _roomService.KickPlayer(SessionToken, WaitingNickname);

        Assert.Throws<FaultException<InvalidSessionFault>>(kickPlayer);
    }

    [Fact]
    public void KickPlayer_HostNotKickable_ThrowsHostNotKickableRejection()
    {
        _privateRoomService.Failure = new RoomRejectedException(RoomRejection.HostNotKickable);

        Action kickPlayer = () => _roomService.KickPlayer(SessionToken, HostNickname);

        Assert.Equal(RoomRejectionReason.HostNotKickable, RecordRejectionReason(kickPlayer));
    }

    [Fact]
    public void KickPlayer_UpdatedRoom_ReturnsSameCodeAndInviteeTimeAtClockTime()
    {
        _privateRoomService.RoomAnswer = CreateRoomWithInvitees();

        RoomState room = _roomService.KickPlayer(SessionToken, WaitingNickname);

        Assert.Equal((RoomCode, FirstInviteeRemainingSeconds), SummarizeCodeAndFirstInvitee(room));
    }

    [Fact]
    public void LeaveRoom_SessionToken_LeavesWithSameTokenAndClockTime()
    {
        _roomService.LeaveRoom(SessionToken);

        Assert.Equal((SessionToken, _now, OneCall), SummarizeTokenRequest(_privateRoomService.LeaveCallCount));
    }

    [Fact]
    public void LeaveRoom_NullSessionToken_DoesNotAskApplication()
    {
        _roomService.LeaveRoom(null);

        Assert.Equal(NoCalls, _privateRoomService.LeaveCallCount);
    }

    [Fact]
    public void LeaveRoom_InvalidSession_ThrowsNothing()
    {
        _privateRoomService.Failure = new InvalidSessionException();
        Action leaveRoom = () => _roomService.LeaveRoom(SessionToken);

        Exception? exception = Record.Exception(leaveRoom);

        Assert.Null(exception);
    }

    [Fact]
    public void LeaveRoom_RoomRepositoryFailure_ThrowsNothing()
    {
        _privateRoomService.Failure = new RoomRepositoryException();
        Action leaveRoom = () => _roomService.LeaveRoom(SessionToken);

        Exception? exception = Record.Exception(leaveRoom);

        Assert.Null(exception);
    }

    [Fact]
    public void LeaveRoom_DatabaseFailure_ThrowsNothing()
    {
        _privateRoomService.Failure = new FakeDbException();
        Action leaveRoom = () => _roomService.LeaveRoom(SessionToken);

        Exception? exception = Record.Exception(leaveRoom);

        Assert.Null(exception);
    }

    [Fact]
    public void FindOwnRoom_SessionToken_FindsWithSameTokenAndClockTime()
    {
        _roomService.FindOwnRoom(SessionToken);

        Assert.Equal((SessionToken, _now, OneCall), SummarizeTokenRequest(_privateRoomService.FindCallCount));
    }

    [Fact]
    public void FindOwnRoom_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action findOwnRoom = () => _roomService.FindOwnRoom(null);

        Assert.Throws<FaultException<InvalidSessionFault>>(findOwnRoom);
    }

    [Fact]
    public void FindOwnRoom_InvalidSession_ThrowsInvalidSessionFault()
    {
        _privateRoomService.Failure = new InvalidSessionException();

        Action findOwnRoom = () => _roomService.FindOwnRoom(SessionToken);

        Assert.Throws<FaultException<InvalidSessionFault>>(findOwnRoom);
    }

    [Fact]
    public void FindOwnRoom_NoRoom_ReturnsNotInRoomWithoutRoom()
    {
        OwnRoomResult result = _roomService.FindOwnRoom(SessionToken);

        Assert.Equal((false, null), (result.IsInRoom, result.Room));
    }

    [Fact]
    public void FindOwnRoom_OwnRoom_ReturnsInRoomWithSameCodeAndInviteeTime()
    {
        _privateRoomService.OwnRoomAnswer = Lookup.Found(CreateRoomWithInvitees());

        OwnRoomResult result = _roomService.FindOwnRoom(SessionToken);

        Assert.Equal((true, (RoomCode, FirstInviteeRemainingSeconds)), (result.IsInRoom, SummarizeCodeAndFirstInvitee(result.Room ?? new RoomState())));
    }

    private static WaitingRoom CreateFourPlayerRoom()
    {
        var identity = new RoomIdentity(RoomId, RoomCode);
        var settings = new RoomSettings(FakeGameModes.CreateFourPlayers(), RoomWalls, RoomClockMinutes);
        var host = new RoomMember(HostAccountId, HostNickname);
        return new WaitingRoom(identity, settings, host);
    }

    private static RoomSnapshot CreateRoomWithMembers()
    {
        WaitingRoom room = CreateFourPlayerRoom();
        room.Admit(new RoomMember(ReadyAccountId, ReadyNickname));
        room.Admit(new RoomMember(WaitingAccountId, WaitingNickname));
        room.SetReady(ReadyAccountId, isReady: true);
        return RoomSnapshot.Capture(room);
    }

    private static RoomSnapshot CreateRoomWithInvitees()
    {
        WaitingRoom room = CreateFourPlayerRoom();
        DateTime firstSentAt = _now.AddSeconds(-SecondsSinceFirstInvitation);
        DateTime secondSentAt = _now.AddSeconds(-SecondsSinceSecondInvitation);
        room.Invite(new RoomInvitation(new RoomMember(FirstInviteeAccountId, FirstInviteeNickname), firstSentAt));
        room.Invite(new RoomInvitation(new RoomMember(SecondInviteeAccountId, SecondInviteeNickname), secondSentAt));
        return RoomSnapshot.Capture(room);
    }

    private static RoomSnapshot CreateHostOnlyRoom(GameModeCode code)
    {
        var gameMode = new GameMode
        {
            Code = code,
            BoardSize = FakeGameModes.ClassicBoardSize,
            PlayerCount = TwoSeats,
            WallsPerPlayer = RoomWalls,
            IsActive = true,
        };
        var identity = new RoomIdentity(RoomId, RoomCode);
        var settings = new RoomSettings(gameMode, RoomWalls, RoomClockMinutes);
        var room = new WaitingRoom(identity, settings, new RoomMember(HostAccountId, HostNickname));
        return RoomSnapshot.Capture(room);
    }

    private static RoomRejectionReason? RecordRejectionReason(Action operation)
    {
        Exception? exception = Record.Exception(operation);
        var rejection = exception as FaultException<RoomRejectedFault>;
        return rejection?.Detail.Reason;
    }

    private static RoomSummary SummarizeRoom(RoomState room)
    {
        RoomOptions options = room.Options ?? new RoomOptions();
        return (room.Code, options.GameMode, options.WallsPerPlayer, options.ClockMinutes, room.SeatCount);
    }

    private static MemberSummary[] SummarizeMembers(RoomState room)
    {
        RoomMemberState[] members = room.Members ?? [];
        return
        [
            .. members
                .Select(member => (member.Nickname, member.SeatIndex, member.IsReady, member.IsHost)),
        ];
    }

    private static InviteeSummary[] SummarizeInvitees(RoomState room)
    {
        RoomInviteeState[] invitees = room.Invitees ?? [];
        return
        [
            .. invitees
                .Select(invitee => (invitee.Nickname, invitee.RemainingSeconds)),
        ];
    }

    private static (string?, int) SummarizeCodeAndFirstInvitee(RoomState room)
    {
        RoomInviteeState firstInvitee = room.Invitees?.First() ?? new RoomInviteeState();
        return (room.Code, firstInvitee.RemainingSeconds);
    }

    private (string, RequestedRoomSettings, DateTime, int) SummarizeSettingsRequest(int callCount)
    {
        return (_privateRoomService.ReceivedSessionToken, _privateRoomService.ReceivedSettings, _privateRoomService.ReceivedNow, callCount);
    }

    private (string, string, DateTime, int) SummarizeJoinRequest()
    {
        return (_privateRoomService.ReceivedSessionToken, _privateRoomService.ReceivedCode, _privateRoomService.ReceivedNow, _privateRoomService.JoinCallCount);
    }

    private (string, bool, DateTime, int) SummarizeReadyRequest()
    {
        return (_privateRoomService.ReceivedSessionToken, _privateRoomService.ReceivedIsReady, _privateRoomService.ReceivedNow, _privateRoomService.SetReadyCallCount);
    }

    private (string, string, DateTime, int) SummarizeKickRequest()
    {
        return (_privateRoomService.ReceivedSessionToken, _privateRoomService.ReceivedNickname, _privateRoomService.ReceivedNow, _privateRoomService.KickCallCount);
    }

    private (string, DateTime, int) SummarizeTokenRequest(int callCount)
    {
        return (_privateRoomService.ReceivedSessionToken, _privateRoomService.ReceivedNow, callCount);
    }
}
