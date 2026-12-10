using System;

namespace Bastion.Server.Application.Rooms.Invitations;

public sealed class RoomInvitationRejectedException : Exception
{
    public RoomInvitationRejectedException(RoomInvitationRejection rejection)
        : this(rejection, TimeSpan.Zero)
    {
    }

    public RoomInvitationRejectedException(RoomInvitationRejection rejection, TimeSpan remainingTime)
        : base($"The room invitation was rejected. Rejection={rejection}")
    {
        Rejection = rejection;
        RemainingTime = remainingTime;
    }

    public RoomInvitationRejection Rejection { get; }

    public TimeSpan RemainingTime { get; }
}
