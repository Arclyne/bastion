using System;

namespace Bastion.Server.Application.Accounts.TwoFactor;

public sealed class EmailCodeNotSentException : Exception
{
    public EmailCodeNotSentException(EmailCodeNotSentReason reason, int remainingSeconds)
        : base($"The email code was not sent. Reason={reason}; RemainingSeconds={remainingSeconds}")
    {
        Reason = reason;
        RemainingSeconds = remainingSeconds;
    }

    public EmailCodeNotSentException(EmailCodeNotSentReason reason, int remainingSeconds, Exception innerException)
        : base($"The email code was not sent. Reason={reason}; RemainingSeconds={remainingSeconds}", innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);

        Reason = reason;
        RemainingSeconds = remainingSeconds;
    }

    public EmailCodeNotSentReason Reason { get; }

    public int RemainingSeconds { get; }
}
