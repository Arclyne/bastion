using System;

namespace Bastion.Server.Application.Registrations;

public sealed class VerificationResendThrottledException : Exception
{
    public VerificationResendThrottledException(int remainingSeconds)
        : base($"A new verification code cannot be sent yet. RemainingSeconds={remainingSeconds}")
    {
        RemainingSeconds = remainingSeconds;
    }

    public int RemainingSeconds { get; }
}
