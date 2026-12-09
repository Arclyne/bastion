using System;
using System.ServiceModel;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Rooms;
using Xunit;

namespace Bastion.Client.Tests.Rooms;

public sealed class TestRoomClient
{
    private const string SessionToken = "session-token";
    private const string RoomCode = "K7M2QX";
    private const RoomRejectionReason UnknownReason = (RoomRejectionReason)99;

    private readonly FakeRoomService _service = new();
    private readonly RoomClient _roomClient;

    public TestRoomClient()
    {
        var channel = new FakeServiceChannel<IRoomService>(_service);
        _roomClient = new RoomClient(channel, new FakeNotificationClient());
    }

    public static TheoryData<RoomRejectionReason> RejectionReasons =>
        EnumTheoryData.ListAllValues<RoomRejectionReason>();

    [Theory]
    [MemberData(nameof(RejectionReasons))]
    public void JoinRoom_RejectedFault_ThrowsSameRejection(RoomRejectionReason reason)
    {
        var fault = new RoomRejectedFault { Reason = reason };
        _service.Failure = new FaultException<RoomRejectedFault>(fault);
        Action joinRoom = () => _roomClient.JoinRoom(SessionToken, RoomCode);

        Exception? exception = Record.Exception(joinRoom);

        var rejected = exception as RoomRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void JoinRoom_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new RoomRejectedFault { Reason = UnknownReason };
        _service.Failure = new FaultException<RoomRejectedFault>(fault);

        Action joinRoom = () => _roomClient.JoinRoom(SessionToken, RoomCode);

        Assert.Throws<ArgumentOutOfRangeException>(joinRoom);
    }
}
