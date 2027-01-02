using System.Collections.Generic;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Rooms.Invitations;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeRoomNotifier : IRoomNotifier
{
    public FakeRoomNotifier()
    {
        UpdatedRooms = [];
        KickedAccountIds = [];
        IdleRooms = [];
        SentInvitations = [];
        EndedInvitations = [];
    }

    public List<NotifiedRoom> UpdatedRooms { get; }

    public List<int> KickedAccountIds { get; }

    public List<RoomSnapshot> IdleRooms { get; }

    public List<InvitationSnapshot> SentInvitations { get; }

    public List<EndedInvitation> EndedInvitations { get; }

    public void NotifyRoomUpdated(RoomSnapshot room, int originAccountId)
    {
        var updatedRoom = new NotifiedRoom(room, originAccountId);
        UpdatedRooms.Add(updatedRoom);
    }

    public void NotifyRoomClosed(RoomSnapshot room, int originAccountId)
    {
    }

    public void NotifyIdleRoomClosed(RoomSnapshot room)
    {
        IdleRooms.Add(room);
    }

    public void NotifyKicked(RoomSnapshot room, int kickedAccountId)
    {
        KickedAccountIds.Add(kickedAccountId);
    }

    public void NotifyInvited(RoomSnapshot room, InvitationSnapshot invitation)
    {
        SentInvitations.Add(invitation);
    }

    public void NotifyInvitationEnded(EndedInvitation endedInvitation)
    {
        EndedInvitations.Add(endedInvitation);
    }
}
