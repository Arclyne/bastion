using System;
using Bastion.Domain.Common;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeRoomKeeper : IRoomKeeper
{
    private const int NoAccountId = 0;
    private const int NoClosedRooms = 0;

    public Exception? Failure { get; set; }

    public Exception? CloseFailure { get; set; }

    public int ReceivedLeavingAccountId { get; private set; } = NoAccountId;

    public DateTime ReceivedNow { get; private set; }

    public int LeaveCallCount { get; private set; }

    public DateTime ReceivedCloseNow { get; private set; }

    public DateTime ReceivedExpiryNow { get; private set; }

    public int ExpiryCallCount { get; private set; }

    public int ReceivedEndedInviteeAccountId { get; private set; } = NoAccountId;

    public RoomSnapshot Open(ConnectedPlayer host, RoomSettings settings, DateTime now)
    {
        throw FakeUnsupportedCall.Create(nameof(Open));
    }

    public RoomSnapshot Join(ConnectedPlayer player, string code, DateTime now)
    {
        throw FakeUnsupportedCall.Create(nameof(Join));
    }

    public RoomSnapshot SetReady(int accountId, bool isReady)
    {
        throw FakeUnsupportedCall.Create(nameof(SetReady));
    }

    public RoomSnapshot ChangeSettings(int accountId, RoomSettings settings, DateTime now)
    {
        throw FakeUnsupportedCall.Create(nameof(ChangeSettings));
    }

    public RoomSnapshot Kick(int hostAccountId, string nickname)
    {
        throw FakeUnsupportedCall.Create(nameof(Kick));
    }

    public int StartMatch(int hostAccountId, DateTime now)
    {
        throw FakeUnsupportedCall.Create(nameof(StartMatch));
    }

    public void Leave(int accountId, DateTime now)
    {
        LeaveCallCount++;
        ReceivedLeavingAccountId = accountId;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }

    public Lookup<RoomSnapshot> FindRoomOf(int accountId)
    {
        throw FakeUnsupportedCall.Create(nameof(FindRoomOf));
    }

    public int CloseRoomsLeftOpen(DateTime now)
    {
        ReceivedCloseNow = now;
        FakeFailure.ThrowIfSet(CloseFailure);
        return NoClosedRooms;
    }

    public RoomSnapshot Invite(int hostAccountId, RoomMember invitee, DateTime now)
    {
        throw FakeUnsupportedCall.Create(nameof(Invite));
    }

    public RoomSnapshot JoinInvited(string hostNickname, int inviteeAccountId, DateTime now)
    {
        throw FakeUnsupportedCall.Create(nameof(JoinInvited));
    }

    public void DeclineInvitation(string hostNickname, int inviteeAccountId)
    {
        throw FakeUnsupportedCall.Create(nameof(DeclineInvitation));
    }

    public void ExpireInvitations(DateTime now)
    {
        ExpiryCallCount++;
        ReceivedExpiryNow = now;
    }

    public void EndInvitationsTo(int inviteeAccountId)
    {
        ReceivedEndedInviteeAccountId = inviteeAccountId;
        FakeFailure.ThrowIfSet(Failure);
    }
}
