using System;

namespace Bastion.Domain.Rooms;

public sealed class RoomInvitation
{
    public RoomInvitation(RoomMember invitee, DateTime sentAt)
    {
        ArgumentNullException.ThrowIfNull(invitee);

        Invitee = invitee;
        ExpiresAt = sentAt + RoomPolicy.InvitationLifetime;
    }

    public RoomMember Invitee { get; }

    public DateTime ExpiresAt { get; }

    public bool IsExpiredAt(DateTime now)
    {
        return now >= ExpiresAt;
    }

    public TimeSpan GetRemainingTime(DateTime now)
    {
        TimeSpan remainingTime = ExpiresAt - now;
        return remainingTime > TimeSpan.Zero ? remainingTime : TimeSpan.Zero;
    }
}
