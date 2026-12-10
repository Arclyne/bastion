using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Notifications.Rooms;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Rooms;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;
using OptionsSummary = (Bastion.Contracts.Rooms.RoomGameMode? GameMode, byte? WallsPerPlayer, byte? ClockMinutes);

namespace Bastion.Client.Tests.Rooms;

public sealed class TestRoomInvitationClient
{
    private const string SessionToken = "session-token";
    private const string HostNickname = "marta_muros";
    private const string InviteeNickname = "kobo";
    private const string FriendCode = "MA3R7T";
    private const string RoomCode = "K7M2QX";
    private const byte WallsPerPlayer = 5;
    private const byte ClockMinutes = 10;
    private const int RemainingSeconds = 45;
    private const RoomInvitationRejectionReason UnknownInvitationReason = (RoomInvitationRejectionReason)99;
    private const RoomRejectionReason UnknownRoomReason = (RoomRejectionReason)99;

    private static readonly PrivateRoomOptions _quickOptions =
        new(PrivateRoomGameMode.Quick, WallsPerPlayer, ClockMinutes);

    private readonly IRoomInvitationService _service = Substitute.For<IRoomInvitationService>();
    private readonly FakeNotificationClient _notificationClient = new();
    private readonly RoomInvitationClient _roomInvitationClient;
    private EventArgs? _receivedEventArgs;

    public TestRoomInvitationClient()
    {
        _service.InviteFriend(default, default).ReturnsForAnyArgs(new RoomState());
        _service.AcceptInvitation(default, default).ReturnsForAnyArgs(new RoomState());
        var channel = new FakeServiceChannel<IRoomInvitationService>(_service);
        _roomInvitationClient = new RoomInvitationClient(channel, _notificationClient);
    }

    public static TheoryData<RoomInvitationRejectionReason> InvitationRejectionReasons =>
        EnumTheoryData.ListAllValues<RoomInvitationRejectionReason>();

    public static TheoryData<RoomRejectionReason> RoomRejectionReasons =>
        EnumTheoryData.ListAllValues<RoomRejectionReason>();

    [Fact]
    public void InvitationReceived_Subscribed_ReceivesTheNotification()
    {
        RoomInvitationReceivedEventArgs invitation = CreateInvitation();
        _roomInvitationClient.InvitationReceived += RecordEvent;

        _notificationClient.RaiseRoomInvitationReceived(invitation);

        Assert.Same(invitation, _receivedEventArgs);
    }

    [Fact]
    public void InvitationReceived_Unsubscribed_IgnoresTheNotification()
    {
        _roomInvitationClient.InvitationReceived += RecordEvent;
        _roomInvitationClient.InvitationReceived -= RecordEvent;

        _notificationClient.RaiseRoomInvitationReceived(CreateInvitation());

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void InvitationEnded_Subscribed_ReceivesTheNotification()
    {
        RoomInvitationEndedEventArgs ending = CreateEnding();
        _roomInvitationClient.InvitationEnded += RecordEvent;

        _notificationClient.RaiseRoomInvitationEnded(ending);

        Assert.Same(ending, _receivedEventArgs);
    }

    [Fact]
    public void InvitationEnded_Unsubscribed_IgnoresTheNotification()
    {
        _roomInvitationClient.InvitationEnded += RecordEvent;
        _roomInvitationClient.InvitationEnded -= RecordEvent;

        _notificationClient.RaiseRoomInvitationEnded(CreateEnding());

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void InviteFriend_NullSessionToken_ThrowsArgumentNullException()
    {
        Action inviteFriend = () => _roomInvitationClient.InviteFriend(null!, FriendCode, _quickOptions);

        Assert.Throws<ArgumentNullException>("sessionToken", inviteFriend);
    }

    [Fact]
    public void InviteFriend_NullFriendCode_ThrowsArgumentNullException()
    {
        Action inviteFriend = () => _roomInvitationClient.InviteFriend(SessionToken, null!, _quickOptions);

        Assert.Throws<ArgumentNullException>("friendCode", inviteFriend);
    }

    [Fact]
    public void InviteFriend_NullOptions_ThrowsArgumentNullException()
    {
        Action inviteFriend = () => _roomInvitationClient.InviteFriend(SessionToken, FriendCode, null!);

        Assert.Throws<ArgumentNullException>("options", inviteFriend);
    }

    [Fact]
    public void InviteFriend_AnyFriend_SendsTokenAndFriendCode()
    {
        _roomInvitationClient.InviteFriend(SessionToken, FriendCode, _quickOptions);

        _service.Received(1).InviteFriend(
            SessionToken,
            Arg.Is<FriendChallenge>(challenge => challenge.FriendCode == FriendCode));
    }

    [Fact]
    public void InviteFriend_AnyOptions_SendsTheOptions()
    {
        OptionsSummary expectedOptions = (RoomGameMode.Quick, WallsPerPlayer, ClockMinutes);

        _roomInvitationClient.InviteFriend(SessionToken, FriendCode, _quickOptions);

        _service.Received(1).InviteFriend(
            Arg.Any<string>(),
            Arg.Is<FriendChallenge>(challenge => Summarize(challenge.Options).Equals(expectedOptions)));
    }

    [Fact]
    public void InviteFriend_ServerRoom_ReturnsTheRoom()
    {
        _service.InviteFriend(default, default).ReturnsForAnyArgs(new RoomState { Code = RoomCode });

        PrivateRoom room = _roomInvitationClient.InviteFriend(SessionToken, FriendCode, _quickOptions);

        Assert.Equal(RoomCode, room.Code);
    }

    [Fact]
    public void InviteFriend_InvitationRejectedFault_KeepsTheRemainingTime()
    {
        var fault = new RoomInvitationRejectedFault
        {
            Reason = RoomInvitationRejectionReason.AlreadyInvited,
            RemainingSeconds = RemainingSeconds,
        };
        _service.InviteFriend(default, default)
            .ThrowsForAnyArgs(new FaultException<RoomInvitationRejectedFault>(fault));
        Action inviteFriend = () => _roomInvitationClient.InviteFriend(SessionToken, FriendCode, _quickOptions);

        Exception? exception = Record.Exception(inviteFriend);

        var rejected = exception as InvitationRejectedException;
        Assert.Equal(TimeSpan.FromSeconds(RemainingSeconds), rejected?.RemainingTime);
    }

    [Fact]
    public void InviteFriend_RoomRejectedFault_KeepsTheRetryDelay()
    {
        var fault = new RoomRejectedFault
        {
            Reason = RoomRejectionReason.TooManyAttempts,
            RetryAfterSeconds = RemainingSeconds,
        };
        _service.InviteFriend(default, default).ThrowsForAnyArgs(new FaultException<RoomRejectedFault>(fault));
        Action inviteFriend = () => _roomInvitationClient.InviteFriend(SessionToken, FriendCode, _quickOptions);

        Exception? exception = Record.Exception(inviteFriend);

        var rejected = exception as RoomRejectedException;
        Assert.Equal(TimeSpan.FromSeconds(RemainingSeconds), rejected?.RetryDelay);
    }

    [Fact]
    public void InviteFriend_LostConnection_ThrowsConnectionLostException()
    {
        _service.InviteFriend(default, default).ThrowsForAnyArgs(new CommunicationException());

        Action inviteFriend = () => _roomInvitationClient.InviteFriend(SessionToken, FriendCode, _quickOptions);

        Assert.Throws<ConnectionLostException>(inviteFriend);
    }

    [Fact]
    public void InviteFriend_TimedOut_ThrowsConnectionLostException()
    {
        _service.InviteFriend(default, default).ThrowsForAnyArgs(new TimeoutException());

        Action inviteFriend = () => _roomInvitationClient.InviteFriend(SessionToken, FriendCode, _quickOptions);

        Assert.Throws<ConnectionLostException>(inviteFriend);
    }

    [Fact]
    public void AcceptInvitation_NullSessionToken_ThrowsArgumentNullException()
    {
        Action acceptInvitation = () => _roomInvitationClient.AcceptInvitation(null!, HostNickname);

        Assert.Throws<ArgumentNullException>("sessionToken", acceptInvitation);
    }

    [Fact]
    public void AcceptInvitation_NullHostNickname_ThrowsArgumentNullException()
    {
        Action acceptInvitation = () => _roomInvitationClient.AcceptInvitation(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("hostNickname", acceptInvitation);
    }

    [Fact]
    public void AcceptInvitation_AnyHost_SendsTokenAndHost()
    {
        _roomInvitationClient.AcceptInvitation(SessionToken, HostNickname);

        _service.Received(1).AcceptInvitation(SessionToken, HostNickname);
    }

    [Fact]
    public void AcceptInvitation_ServerRoom_ReturnsTheRoom()
    {
        _service.AcceptInvitation(default, default).ReturnsForAnyArgs(new RoomState { Code = RoomCode });

        PrivateRoom room = _roomInvitationClient.AcceptInvitation(SessionToken, HostNickname);

        Assert.Equal(RoomCode, room.Code);
    }

    [Theory]
    [MemberData(nameof(InvitationRejectionReasons))]
    public void AcceptInvitation_InvitationRejectedFault_ThrowsSameRejection(RoomInvitationRejectionReason reason)
    {
        var fault = new RoomInvitationRejectedFault { Reason = reason };
        _service.AcceptInvitation(default, default)
            .ThrowsForAnyArgs(new FaultException<RoomInvitationRejectedFault>(fault));
        Action acceptInvitation = () => _roomInvitationClient.AcceptInvitation(SessionToken, HostNickname);

        Exception? exception = Record.Exception(acceptInvitation);

        var rejected = exception as InvitationRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void AcceptInvitation_UnknownInvitationReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new RoomInvitationRejectedFault { Reason = UnknownInvitationReason };
        _service.AcceptInvitation(default, default)
            .ThrowsForAnyArgs(new FaultException<RoomInvitationRejectedFault>(fault));

        Action acceptInvitation = () => _roomInvitationClient.AcceptInvitation(SessionToken, HostNickname);

        Assert.Throws<ArgumentOutOfRangeException>(acceptInvitation);
    }

    [Theory]
    [MemberData(nameof(RoomRejectionReasons))]
    public void AcceptInvitation_RoomRejectedFault_ThrowsSameRejection(RoomRejectionReason reason)
    {
        var fault = new RoomRejectedFault { Reason = reason };
        _service.AcceptInvitation(default, default).ThrowsForAnyArgs(new FaultException<RoomRejectedFault>(fault));
        Action acceptInvitation = () => _roomInvitationClient.AcceptInvitation(SessionToken, HostNickname);

        Exception? exception = Record.Exception(acceptInvitation);

        var rejected = exception as RoomRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void AcceptInvitation_UnknownRoomReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new RoomRejectedFault { Reason = UnknownRoomReason };
        _service.AcceptInvitation(default, default).ThrowsForAnyArgs(new FaultException<RoomRejectedFault>(fault));

        Action acceptInvitation = () => _roomInvitationClient.AcceptInvitation(SessionToken, HostNickname);

        Assert.Throws<ArgumentOutOfRangeException>(acceptInvitation);
    }

    [Fact]
    public void AcceptInvitation_UntypedFault_ThrowsServerErrorException()
    {
        _service.AcceptInvitation(default, default).ThrowsForAnyArgs(new FaultException());

        Action acceptInvitation = () => _roomInvitationClient.AcceptInvitation(SessionToken, HostNickname);

        Assert.Throws<ServerErrorException>(acceptInvitation);
    }

    [Fact]
    public void AcceptInvitation_LostConnection_ThrowsConnectionLostException()
    {
        _service.AcceptInvitation(default, default).ThrowsForAnyArgs(new CommunicationException());

        Action acceptInvitation = () => _roomInvitationClient.AcceptInvitation(SessionToken, HostNickname);

        Assert.Throws<ConnectionLostException>(acceptInvitation);
    }

    [Fact]
    public void DeclineInvitation_NullSessionToken_ThrowsArgumentNullException()
    {
        Action declineInvitation = () => _roomInvitationClient.DeclineInvitation(null!, HostNickname);

        Assert.Throws<ArgumentNullException>("sessionToken", declineInvitation);
    }

    [Fact]
    public void DeclineInvitation_NullHostNickname_ThrowsArgumentNullException()
    {
        Action declineInvitation = () => _roomInvitationClient.DeclineInvitation(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("hostNickname", declineInvitation);
    }

    [Fact]
    public void DeclineInvitation_AnyHost_SendsTokenAndHost()
    {
        _roomInvitationClient.DeclineInvitation(SessionToken, HostNickname);

        _service.Received(1).DeclineInvitation(SessionToken, HostNickname);
    }

    [Fact]
    public void DeclineInvitation_InvitationRejectedFault_ThrowsInvitationRejectedException()
    {
        var fault = new RoomInvitationRejectedFault { Reason = RoomInvitationRejectionReason.NoLongerValid };
        _service
            .WhenForAnyArgs(service => service.DeclineInvitation(default, default))
            .Throw(new FaultException<RoomInvitationRejectedFault>(fault));
        Action declineInvitation = () => _roomInvitationClient.DeclineInvitation(SessionToken, HostNickname);

        Exception? exception = Record.Exception(declineInvitation);

        var rejected = exception as InvitationRejectedException;
        Assert.Equal(InvitationRejection.NoLongerValid, rejected?.Rejection);
    }

    [Fact]
    public void DeclineInvitation_TimedOut_ThrowsConnectionLostException()
    {
        _service.WhenForAnyArgs(service => service.DeclineInvitation(default, default)).Throw(new TimeoutException());

        Action declineInvitation = () => _roomInvitationClient.DeclineInvitation(SessionToken, HostNickname);

        Assert.Throws<ConnectionLostException>(declineInvitation);
    }

    private static RoomInvitationReceivedEventArgs CreateInvitation()
    {
        var remainingTime = TimeSpan.FromSeconds(RemainingSeconds);
        return new RoomInvitationReceivedEventArgs(HostNickname, _quickOptions, remainingTime);
    }

    private static RoomInvitationEndedEventArgs CreateEnding()
    {
        return new RoomInvitationEndedEventArgs(HostNickname, InviteeNickname, InvitationEndReason.Declined);
    }

    private static OptionsSummary Summarize(RoomOptions? options)
    {
        return (options?.GameMode, options?.WallsPerPlayer, options?.ClockMinutes);
    }

    private void RecordEvent(object? sender, EventArgs e)
    {
        _receivedEventArgs = e;
    }
}
