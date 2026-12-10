using System;

namespace Bastion.Server.Application.Accounts.Guests;

public sealed class GuestEntryRejectedException : Exception
{
    public GuestEntryRejectedException(int remainingMinutes)
        : base($"This address reached the limit of guest entries. RemainingMinutes={remainingMinutes}")
    {
        RemainingMinutes = remainingMinutes;
    }

    public int RemainingMinutes { get; }
}
