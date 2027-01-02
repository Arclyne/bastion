using Bastion.Server.Application.Rooms.Invitations;

namespace Bastion.Server.Application.Rooms;

public interface IRoomNotifier
{
    void NotifyRoomUpdated(RoomSnapshot room, int originAccountId);

    void NotifyRoomClosed(RoomSnapshot room, int originAccountId);

    void NotifyIdleRoomClosed(RoomSnapshot room);

    void NotifyKicked(RoomSnapshot room, int kickedAccountId);

    void NotifyInvited(RoomSnapshot room, InvitationSnapshot invitation);

    void NotifyInvitationEnded(EndedInvitation endedInvitation);
}
