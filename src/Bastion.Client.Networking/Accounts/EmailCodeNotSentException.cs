using System;

namespace Bastion.Client.Networking.Accounts;

public sealed class EmailCodeNotSentException : Exception
{
    public EmailCodeNotSentException(EmailCodeNotSentReason reason, TimeSpan retryDelay, Exception innerException)
        : base($"The server did not send the email code. Reason={reason}", innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);

        Reason = reason;
        RetryDelay = retryDelay;
    }

    public EmailCodeNotSentReason Reason { get; }

    public TimeSpan RetryDelay { get; }
}
