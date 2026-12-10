using System;

namespace Bastion.Server.Application.Rooms.Invitations;

public sealed record EndedInvitation
{
    public EndedInvitation(RoomSnapshot room, InvitationSnapshot invitation, RoomInvitationEndReason reason)
    {
        ArgumentNullException.ThrowIfNull(room);
        ArgumentNullException.ThrowIfNull(invitation);

        Room = room;
        Invitation = invitation;
        Reason = reason;
    }

    public RoomSnapshot Room { get; }

    public InvitationSnapshot Invitation { get; }

    public RoomInvitationEndReason Reason { get; }
}
