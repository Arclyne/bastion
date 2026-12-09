using System;
using System.ServiceModel;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Rooms;
using Xunit;

namespace Bastion.Client.Tests.Rooms;

public sealed class TestRoomInvitationClient
{
    private const string SessionToken = "session-token";
    private const string HostNickname = "marta_muros";
    private const RoomInvitationRejectionReason UnknownInvitationReason = (RoomInvitationRejectionReason)99;
    private const RoomRejectionReason UnknownRoomReason = (RoomRejectionReason)99;

    private readonly FakeRoomInvitationService _service = new();
    private readonly RoomInvitationClient _roomInvitationClient;

    public TestRoomInvitationClient()
    {
        var channel = new FakeServiceChannel<IRoomInvitationService>(_service);
        _roomInvitationClient = new RoomInvitationClient(channel, new FakeNotificationClient());
    }

    public static TheoryData<RoomInvitationRejectionReason> InvitationRejectionReasons =>
        EnumTheoryData.ListAllValues<RoomInvitationRejectionReason>();

    public static TheoryData<RoomRejectionReason> RoomRejectionReasons =>
        EnumTheoryData.ListAllValues<RoomRejectionReason>();

    [Theory]
    [MemberData(nameof(InvitationRejectionReasons))]
    public void AcceptInvitation_InvitationRejectedFault_ThrowsSameRejection(RoomInvitationRejectionReason reason)
    {
        var fault = new RoomInvitationRejectedFault { Reason = reason };
        _service.Failure = new FaultException<RoomInvitationRejectedFault>(fault);
        Action acceptInvitation = () => _roomInvitationClient.AcceptInvitation(SessionToken, HostNickname);

        Exception? exception = Record.Exception(acceptInvitation);

        var rejected = exception as InvitationRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void AcceptInvitation_UnknownInvitationReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new RoomInvitationRejectedFault { Reason = UnknownInvitationReason };
        _service.Failure = new FaultException<RoomInvitationRejectedFault>(fault);

        Action acceptInvitation = () => _roomInvitationClient.AcceptInvitation(SessionToken, HostNickname);

        Assert.Throws<ArgumentOutOfRangeException>(acceptInvitation);
    }

    [Theory]
    [MemberData(nameof(RoomRejectionReasons))]
    public void AcceptInvitation_RoomRejectedFault_ThrowsSameRejection(RoomRejectionReason reason)
    {
        var fault = new RoomRejectedFault { Reason = reason };
        _service.Failure = new FaultException<RoomRejectedFault>(fault);
        Action acceptInvitation = () => _roomInvitationClient.AcceptInvitation(SessionToken, HostNickname);

        Exception? exception = Record.Exception(acceptInvitation);

        var rejected = exception as RoomRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void AcceptInvitation_UnknownRoomReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new RoomRejectedFault { Reason = UnknownRoomReason };
        _service.Failure = new FaultException<RoomRejectedFault>(fault);

        Action acceptInvitation = () => _roomInvitationClient.AcceptInvitation(SessionToken, HostNickname);

        Assert.Throws<ArgumentOutOfRangeException>(acceptInvitation);
    }
}
