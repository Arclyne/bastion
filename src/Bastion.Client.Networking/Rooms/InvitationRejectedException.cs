using System;

namespace Bastion.Client.Networking.Rooms;

public sealed class InvitationRejectedException : Exception
{
    public InvitationRejectedException(InvitationRejection rejection, TimeSpan remainingTime, Exception innerException)
        : base($"The invitation request was rejected. Rejection={rejection}", innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);

        Rejection = rejection;
        RemainingTime = remainingTime;
    }

    public InvitationRejection Rejection { get; }

    public TimeSpan RemainingTime { get; }
}
