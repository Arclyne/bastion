using System;
using System.Reflection;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Notifications.Rooms;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Rooms;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bastion.Client.Tests.Rooms;

public sealed class TestRoomClient
{
    private const string SessionToken = "session-token";
    private const string RoomCode = "K7M2QX";
    private const string HostNickname = "marta_muros";
    private const string GuestNickname = "kobo";
    private const string InviteeNickname = "nadia";
    private const byte WallsPerPlayer = 5;
    private const byte ClockMinutes = 10;
    private const int FourSeats = 4;
    private const int HostSeat = 0;
    private const int GuestSeat = 1;
    private const int RetryAfterSeconds = 30;
    private const RoomRejectionReason UnknownReason = (RoomRejectionReason)99;
    private const PrivateRoomGameMode UnknownGameMode = (PrivateRoomGameMode)99;
    private const RoomGameMode UnknownServerGameMode = (RoomGameMode)99;

    private static readonly PrivateRoomOptions _fourPlayerOptions =
        new(PrivateRoomGameMode.FourPlayers, WallsPerPlayer, ClockMinutes);

    private readonly IRoomService _service = Substitute.For<IRoomService>();
    private readonly FakeNotificationClient _notificationClient = new();
    private readonly RoomClient _roomClient;
    private EventArgs? _receivedEventArgs;

    public TestRoomClient()
    {
        AnswerWithRoom(new RoomState());
        _service.FindOwnRoom(default).ReturnsForAnyArgs(new OwnRoomResult());
        var channel = new FakeServiceChannel<IRoomService>(_service);
        _roomClient = new RoomClient(channel, _notificationClient);
    }

    public static TheoryData<RoomRejectionReason> RejectionReasons =>
        EnumTheoryData.ListAllValues<RoomRejectionReason>();

    public static TheoryData<PrivateRoomGameMode> GameModes => EnumTheoryData.ListAllValues<PrivateRoomGameMode>();

    public static TheoryData<RoomGameMode> ServerGameModes => EnumTheoryData.ListAllValues<RoomGameMode>();

    [Fact]
    public void RoomUpdated_Subscribed_ReceivesTheNotification()
    {
        var update = new RoomUpdatedEventArgs(CreateRoom());
        _roomClient.RoomUpdated += RecordEvent;

        _notificationClient.RaiseRoomUpdated(update);

        Assert.Same(update, _receivedEventArgs);
    }

    [Fact]
    public void RoomUpdated_Unsubscribed_IgnoresTheNotification()
    {
        _roomClient.RoomUpdated += RecordEvent;
        _roomClient.RoomUpdated -= RecordEvent;

        _notificationClient.RaiseRoomUpdated(new RoomUpdatedEventArgs(CreateRoom()));

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void RoomClosed_Subscribed_ReceivesTheNotification()
    {
        var closing = new RoomClosedEventArgs(RoomCode, RoomCloseReason.HostLeft);
        _roomClient.RoomClosed += RecordEvent;

        _notificationClient.RaiseRoomClosed(closing);

        Assert.Same(closing, _receivedEventArgs);
    }

    [Fact]
    public void RoomClosed_Unsubscribed_IgnoresTheNotification()
    {
        _roomClient.RoomClosed += RecordEvent;
        _roomClient.RoomClosed -= RecordEvent;

        _notificationClient.RaiseRoomClosed(new RoomClosedEventArgs(RoomCode, RoomCloseReason.HostLeft));

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void MatchTakenOver_Subscribed_ReceivesTheNotification()
    {
        _roomClient.MatchTakenOver += RecordEvent;

        _notificationClient.RaiseMatchTakenOver();

        Assert.Same(EventArgs.Empty, _receivedEventArgs);
    }

    [Fact]
    public void MatchTakenOver_Unsubscribed_IgnoresTheNotification()
    {
        _roomClient.MatchTakenOver += RecordEvent;
        _roomClient.MatchTakenOver -= RecordEvent;

        _notificationClient.RaiseMatchTakenOver();

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void Disconnected_Subscribed_ReceivesTheNotification()
    {
        _roomClient.Disconnected += RecordEvent;

        _notificationClient.RaiseDisconnected();

        Assert.Same(EventArgs.Empty, _receivedEventArgs);
    }

    [Fact]
    public void Disconnected_Unsubscribed_IgnoresTheNotification()
    {
        _roomClient.Disconnected += RecordEvent;
        _roomClient.Disconnected -= RecordEvent;

        _notificationClient.RaiseDisconnected();

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void CreateRoom_NullSessionToken_ThrowsArgumentNullException()
    {
        Action createRoom = () => _roomClient.CreateRoom(null!, _fourPlayerOptions);

        Assert.Throws<ArgumentNullException>("sessionToken", createRoom);
    }

    [Fact]
    public void CreateRoom_NullOptions_ThrowsArgumentNullException()
    {
        Action createRoom = () => _roomClient.CreateRoom(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("options", createRoom);
    }

    [Fact]
    public void CreateRoom_AnyOptions_SendsTokenAndOptions()
    {
        _roomClient.CreateRoom(SessionToken, _fourPlayerOptions);

        _service.Received(1).CreateRoom(SessionToken, Arg.Is<RoomOptions>(options => IsExpectedOptions(options)));
    }

    [Theory]
    [MemberData(nameof(GameModes))]
    public void CreateRoom_AnyGameMode_SendsSameGameMode(PrivateRoomGameMode gameMode)
    {
        PrivateRoomOptions options = _fourPlayerOptions with { GameMode = gameMode };

        _roomClient.CreateRoom(SessionToken, options);

        _service.Received(1).CreateRoom(
            Arg.Any<string>(),
            Arg.Is<RoomOptions>(sentOptions => sentOptions.GameMode.ToString() == gameMode.ToString()));
    }

    [Fact]
    public void CreateRoom_UnknownGameMode_ThrowsArgumentOutOfRangeException()
    {
        PrivateRoomOptions options = _fourPlayerOptions with { GameMode = UnknownGameMode };

        Action createRoom = () => _roomClient.CreateRoom(SessionToken, options);

        Assert.Throws<ArgumentOutOfRangeException>(createRoom);
    }

    [Fact]
    public void CreateRoom_ServerRoom_KeepsTheCode()
    {
        AnswerWithRoom(CreateState());

        PrivateRoom room = _roomClient.CreateRoom(SessionToken, _fourPlayerOptions);

        Assert.Equal(RoomCode, room.Code);
    }

    [Fact]
    public void CreateRoom_ServerRoom_KeepsTheSeatCount()
    {
        AnswerWithRoom(CreateState());

        PrivateRoom room = _roomClient.CreateRoom(SessionToken, _fourPlayerOptions);

        Assert.Equal(FourSeats, room.SeatCount);
    }

    [Fact]
    public void CreateRoom_ServerRoom_KeepsTheOptions()
    {
        AnswerWithRoom(CreateState());

        PrivateRoom room = _roomClient.CreateRoom(SessionToken, _fourPlayerOptions);

        Assert.Equal(_fourPlayerOptions, room.Options);
    }

    [Theory]
    [MemberData(nameof(ServerGameModes))]
    public void CreateRoom_AnyServerGameMode_KeepsSameGameMode(RoomGameMode gameMode)
    {
        AnswerWithRoom(new RoomState { Options = new RoomOptions { GameMode = gameMode } });

        PrivateRoom room = _roomClient.CreateRoom(SessionToken, _fourPlayerOptions);

        Assert.Equal(gameMode.ToString(), room.Options.GameMode.ToString());
    }

    [Fact]
    public void CreateRoom_UnknownServerGameMode_ThrowsArgumentOutOfRangeException()
    {
        AnswerWithRoom(new RoomState { Options = new RoomOptions { GameMode = UnknownServerGameMode } });

        Action createRoom = () => _roomClient.CreateRoom(SessionToken, _fourPlayerOptions);

        Assert.Throws<ArgumentOutOfRangeException>(createRoom);
    }

    [Fact]
    public void CreateRoom_MembersOutOfOrder_SortsThemBySeat()
    {
        AnswerWithRoom(CreateState());

        PrivateRoom room = _roomClient.CreateRoom(SessionToken, _fourPlayerOptions);

        Assert.Equal(HostNickname, room.Members[0].Nickname);
    }

    [Fact]
    public void CreateRoom_ServerMember_KeepsTheMember()
    {
        AnswerWithRoom(CreateState());
        var expectedMember = new PrivateRoomMember
        {
            Nickname = HostNickname,
            SeatIndex = HostSeat,
            IsReady = true,
            IsHost = true,
        };

        PrivateRoom room = _roomClient.CreateRoom(SessionToken, _fourPlayerOptions);

        Assert.Equal(expectedMember, room.Members[0]);
    }

    [Fact]
    public void CreateRoom_ServerInvitee_KeepsTheNickname()
    {
        AnswerWithRoom(CreateState());

        PrivateRoom room = _roomClient.CreateRoom(SessionToken, _fourPlayerOptions);

        Assert.Equal(InviteeNickname, room.Invitees[0].Nickname);
    }

    [Fact]
    public void CreateRoom_EmptyServerRoom_UsesEmptyCode()
    {
        PrivateRoom room = _roomClient.CreateRoom(SessionToken, _fourPlayerOptions);

        Assert.Equal(string.Empty, room.Code);
    }

    [Fact]
    public void CreateRoom_EmptyServerRoom_UsesDefaultOptions()
    {
        var expectedOptions = new PrivateRoomOptions(PrivateRoomGameMode.Classic, default, default);

        PrivateRoom room = _roomClient.CreateRoom(SessionToken, _fourPlayerOptions);

        Assert.Equal(expectedOptions, room.Options);
    }

    [Fact]
    public void CreateRoom_EmptyServerRoom_HasNoMembers()
    {
        PrivateRoom room = _roomClient.CreateRoom(SessionToken, _fourPlayerOptions);

        Assert.Empty(room.Members);
    }

    [Fact]
    public void CreateRoom_EmptyServerRoom_HasNoInvitees()
    {
        PrivateRoom room = _roomClient.CreateRoom(SessionToken, _fourPlayerOptions);

        Assert.Empty(room.Invitees);
    }

    [Fact]
    public void CreateRoom_NamelessMember_UsesEmptyNickname()
    {
        AnswerWithRoom(new RoomState { Members = [new RoomMemberState()] });

        PrivateRoom room = _roomClient.CreateRoom(SessionToken, _fourPlayerOptions);

        Assert.Equal(string.Empty, room.Members[0].Nickname);
    }

    [Fact]
    public void CreateRoom_NamelessInvitee_UsesEmptyNickname()
    {
        AnswerWithRoom(new RoomState { Invitees = [new RoomInviteeState()] });

        PrivateRoom room = _roomClient.CreateRoom(SessionToken, _fourPlayerOptions);

        Assert.Equal(string.Empty, room.Invitees[0].Nickname);
    }

    [Fact]
    public void CreateRoom_RejectedFault_KeepsTheRetryDelay()
    {
        var fault = new RoomRejectedFault
        {
            Reason = RoomRejectionReason.TooManyAttempts,
            RetryAfterSeconds = RetryAfterSeconds,
        };
        _service.CreateRoom(default, default).ThrowsForAnyArgs(new FaultException<RoomRejectedFault>(fault));
        Action createRoom = () => _roomClient.CreateRoom(SessionToken, _fourPlayerOptions);

        Exception? exception = Record.Exception(createRoom);

        var rejected = exception as RoomRejectedException;
        Assert.Equal(TimeSpan.FromSeconds(RetryAfterSeconds), rejected?.RetryDelay);
    }

    [Fact]
    public void CreateRoom_LostConnection_ThrowsConnectionLostException()
    {
        _service.CreateRoom(default, default).ThrowsForAnyArgs(new CommunicationException());

        Action createRoom = () => _roomClient.CreateRoom(SessionToken, _fourPlayerOptions);

        Assert.Throws<ConnectionLostException>(createRoom);
    }

    [Fact]
    public void CreateRoom_TimedOut_ThrowsConnectionLostException()
    {
        _service.CreateRoom(default, default).ThrowsForAnyArgs(new TimeoutException());

        Action createRoom = () => _roomClient.CreateRoom(SessionToken, _fourPlayerOptions);

        Assert.Throws<ConnectionLostException>(createRoom);
    }

    [Fact]
    public void JoinRoom_NullSessionToken_ThrowsArgumentNullException()
    {
        Action joinRoom = () => _roomClient.JoinRoom(null!, RoomCode);

        Assert.Throws<ArgumentNullException>("sessionToken", joinRoom);
    }

    [Fact]
    public void JoinRoom_NullCode_ThrowsArgumentNullException()
    {
        Action joinRoom = () => _roomClient.JoinRoom(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("code", joinRoom);
    }

    [Fact]
    public void JoinRoom_AnyCode_SendsTokenAndCode()
    {
        _roomClient.JoinRoom(SessionToken, RoomCode);

        _service.Received(1).JoinRoom(SessionToken, RoomCode);
    }

    [Fact]
    public void JoinRoom_ServerRoom_ReturnsTheRoom()
    {
        AnswerWithRoom(CreateState());

        PrivateRoom room = _roomClient.JoinRoom(SessionToken, RoomCode);

        Assert.Equal(RoomCode, room.Code);
    }

    [Theory]
    [MemberData(nameof(RejectionReasons))]
    public void JoinRoom_RejectedFault_ThrowsSameRejection(RoomRejectionReason reason)
    {
        var fault = new RoomRejectedFault { Reason = reason };
        _service.JoinRoom(default, default).ThrowsForAnyArgs(new FaultException<RoomRejectedFault>(fault));
        Action joinRoom = () => _roomClient.JoinRoom(SessionToken, RoomCode);

        Exception? exception = Record.Exception(joinRoom);

        var rejected = exception as RoomRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void JoinRoom_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new RoomRejectedFault { Reason = UnknownReason };
        _service.JoinRoom(default, default).ThrowsForAnyArgs(new FaultException<RoomRejectedFault>(fault));

        Action joinRoom = () => _roomClient.JoinRoom(SessionToken, RoomCode);

        Assert.Throws<ArgumentOutOfRangeException>(joinRoom);
    }

    [Fact]
    public void JoinRoom_UntypedFault_ThrowsServerErrorException()
    {
        _service.JoinRoom(default, default).ThrowsForAnyArgs(new FaultException());

        Action joinRoom = () => _roomClient.JoinRoom(SessionToken, RoomCode);

        Assert.Throws<ServerErrorException>(joinRoom);
    }

    [Fact]
    public void SetReady_NullSessionToken_ThrowsArgumentNullException()
    {
        Action setReady = () => _roomClient.SetReady(null!, true);

        Assert.Throws<ArgumentNullException>("sessionToken", setReady);
    }

    [Fact]
    public void SetReady_Ready_SendsTokenAndReadiness()
    {
        _roomClient.SetReady(SessionToken, true);

        _service.Received(1).SetReady(SessionToken, true);
    }

    [Fact]
    public void SetReady_NotReady_SendsNotReady()
    {
        _roomClient.SetReady(SessionToken, false);

        _service.Received(1).SetReady(Arg.Any<string>(), false);
    }

    [Fact]
    public void SetReady_ServerRoom_ReturnsTheRoom()
    {
        AnswerWithRoom(CreateState());

        PrivateRoom room = _roomClient.SetReady(SessionToken, true);

        Assert.Equal(RoomCode, room.Code);
    }

    [Fact]
    public void ChangeOptions_NullSessionToken_ThrowsArgumentNullException()
    {
        Action changeOptions = () => _roomClient.ChangeOptions(null!, _fourPlayerOptions);

        Assert.Throws<ArgumentNullException>("sessionToken", changeOptions);
    }

    [Fact]
    public void ChangeOptions_NullOptions_ThrowsArgumentNullException()
    {
        Action changeOptions = () => _roomClient.ChangeOptions(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("options", changeOptions);
    }

    [Fact]
    public void ChangeOptions_AnyOptions_SendsTokenAndOptions()
    {
        _roomClient.ChangeOptions(SessionToken, _fourPlayerOptions);

        _service.Received(1).ChangeOptions(SessionToken, Arg.Is<RoomOptions>(options => IsExpectedOptions(options)));
    }

    [Fact]
    public void ChangeOptions_ServerRoom_ReturnsTheRoom()
    {
        AnswerWithRoom(CreateState());

        PrivateRoom room = _roomClient.ChangeOptions(SessionToken, _fourPlayerOptions);

        Assert.Equal(RoomCode, room.Code);
    }

    [Fact]
    public void StartMatch_NullSessionToken_ThrowsArgumentNullException()
    {
        Action startMatch = () => _roomClient.StartMatch(null!);

        Assert.Throws<ArgumentNullException>("sessionToken", startMatch);
    }

    [Fact]
    public void StartMatch_AnyToken_SendsTheToken()
    {
        _roomClient.StartMatch(SessionToken);

        _service.Received(1).StartMatch(SessionToken);
    }

    [Fact]
    public void StartMatch_RejectedFault_ThrowsRoomRejectedException()
    {
        var fault = new RoomRejectedFault { Reason = RoomRejectionReason.NotReadyToStart };
        _service
            .WhenForAnyArgs(service => service.StartMatch(default))
            .Throw(new FaultException<RoomRejectedFault>(fault));
        Action startMatch = () => _roomClient.StartMatch(SessionToken);

        Exception? exception = Record.Exception(startMatch);

        var rejected = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.NotReadyToStart, rejected?.Rejection);
    }

    [Fact]
    public void StartMatch_LostConnection_ThrowsConnectionLostException()
    {
        _service.WhenForAnyArgs(service => service.StartMatch(default)).Throw(new CommunicationException());

        Action startMatch = () => _roomClient.StartMatch(SessionToken);

        Assert.Throws<ConnectionLostException>(startMatch);
    }

    [Fact]
    public void KickPlayer_NullSessionToken_ThrowsArgumentNullException()
    {
        Action kickPlayer = () => _roomClient.KickPlayer(null!, GuestNickname);

        Assert.Throws<ArgumentNullException>("sessionToken", kickPlayer);
    }

    [Fact]
    public void KickPlayer_NullNickname_ThrowsArgumentNullException()
    {
        Action kickPlayer = () => _roomClient.KickPlayer(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("nickname", kickPlayer);
    }

    [Fact]
    public void KickPlayer_AnyNickname_SendsTokenAndNickname()
    {
        _roomClient.KickPlayer(SessionToken, GuestNickname);

        _service.Received(1).KickPlayer(SessionToken, GuestNickname);
    }

    [Fact]
    public void KickPlayer_ServerRoom_ReturnsTheRoom()
    {
        AnswerWithRoom(CreateState());

        PrivateRoom room = _roomClient.KickPlayer(SessionToken, GuestNickname);

        Assert.Equal(RoomCode, room.Code);
    }

    [Fact]
    public void LeaveRoom_NullSessionToken_ThrowsArgumentNullException()
    {
        Action leaveRoom = () => _roomClient.LeaveRoom(null!);

        Assert.Throws<ArgumentNullException>("sessionToken", leaveRoom);
    }

    [Fact]
    public void LeaveRoom_AnyToken_SendsTheToken()
    {
        _roomClient.LeaveRoom(SessionToken);

        _service.Received(1).LeaveRoom(SessionToken);
    }

    [Fact]
    public void LeaveRoom_Contract_AnswersTheClient()
    {
        MethodInfo leaveRoom = typeof(IRoomService).GetMethod(nameof(IRoomService.LeaveRoom))!;

        OperationContractAttribute? operation = leaveRoom.GetCustomAttribute<OperationContractAttribute>();

        Assert.False(operation?.IsOneWay);
    }

    [Fact]
    public void LeaveRoom_TimedOut_ThrowsConnectionLostException()
    {
        _service.WhenForAnyArgs(service => service.LeaveRoom(default)).Throw(new TimeoutException());

        Action leaveRoom = () => _roomClient.LeaveRoom(SessionToken);

        Assert.Throws<ConnectionLostException>(leaveRoom);
    }

    [Fact]
    public void FindOwnRoom_NullSessionToken_ThrowsArgumentNullException()
    {
        Action findOwnRoom = () => _roomClient.FindOwnRoom(null!);

        Assert.Throws<ArgumentNullException>("sessionToken", findOwnRoom);
    }

    [Fact]
    public void FindOwnRoom_AnyToken_SendsTheToken()
    {
        _roomClient.FindOwnRoom(SessionToken);

        _service.Received(1).FindOwnRoom(SessionToken);
    }

    [Fact]
    public void FindOwnRoom_InRoom_IsInRoom()
    {
        _service.FindOwnRoom(default).ReturnsForAnyArgs(new OwnRoomResult { IsInRoom = true, Room = CreateState() });

        OwnRoom ownRoom = _roomClient.FindOwnRoom(SessionToken);

        Assert.True(ownRoom.IsInRoom);
    }

    [Fact]
    public void FindOwnRoom_InRoom_ReturnsTheRoom()
    {
        _service.FindOwnRoom(default).ReturnsForAnyArgs(new OwnRoomResult { IsInRoom = true, Room = CreateState() });

        OwnRoom ownRoom = _roomClient.FindOwnRoom(SessionToken);

        Assert.Equal(RoomCode, ownRoom.GetRoom().Code);
    }

    [Fact]
    public void FindOwnRoom_NotInRoom_IsOutsideRoom()
    {
        _service.FindOwnRoom(default).ReturnsForAnyArgs(new OwnRoomResult { IsInRoom = false, Room = CreateState() });

        OwnRoom ownRoom = _roomClient.FindOwnRoom(SessionToken);

        Assert.False(ownRoom.IsInRoom);
    }

    [Fact]
    public void FindOwnRoom_LostConnection_ThrowsConnectionLostException()
    {
        _service.FindOwnRoom(default).ThrowsForAnyArgs(new CommunicationException());

        Action findOwnRoom = () => _roomClient.FindOwnRoom(SessionToken);

        Assert.Throws<ConnectionLostException>(findOwnRoom);
    }

    private static PrivateRoom CreateRoom()
    {
        return new PrivateRoom
        {
            Code = RoomCode,
            Options = _fourPlayerOptions,
            SeatCount = FourSeats,
            Members = [],
        };
    }

    private static RoomState CreateState()
    {
        var host = new RoomMemberState
        {
            Nickname = HostNickname,
            SeatIndex = HostSeat,
            IsReady = true,
            IsHost = true,
        };
        var guest = new RoomMemberState { Nickname = GuestNickname, SeatIndex = GuestSeat };
        var state = new RoomState
        {
            Code = RoomCode,
            Options = new RoomOptions
            {
                GameMode = RoomGameMode.FourPlayers,
                WallsPerPlayer = WallsPerPlayer,
                ClockMinutes = ClockMinutes,
            },
            SeatCount = FourSeats,
            Members = [guest, host],
            Invitees = [new RoomInviteeState { Nickname = InviteeNickname }],
        };
        return state;
    }

    private static bool IsExpectedOptions(RoomOptions options)
    {
        return options.GameMode == RoomGameMode.FourPlayers
            && options.WallsPerPlayer == WallsPerPlayer
            && options.ClockMinutes == ClockMinutes;
    }

    private void AnswerWithRoom(RoomState room)
    {
        _service.CreateRoom(default, default).ReturnsForAnyArgs(room);
        _service.JoinRoom(default, default).ReturnsForAnyArgs(room);
        _service.SetReady(default, default).ReturnsForAnyArgs(room);
        _service.ChangeOptions(default, default).ReturnsForAnyArgs(room);
        _service.KickPlayer(default, default).ReturnsForAnyArgs(room);
    }

    private void RecordEvent(object? sender, EventArgs e)
    {
        _receivedEventArgs = e;
    }
}
