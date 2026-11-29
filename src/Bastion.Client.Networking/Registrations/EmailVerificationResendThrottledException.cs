using System;

namespace Bastion.Client.Networking.Registrations;

public sealed class EmailVerificationResendThrottledException : Exception
{
    public EmailVerificationResendThrottledException(TimeSpan retryDelay, Exception innerException)
        : base($"The server cannot send a new verification code yet. RetryDelay={retryDelay}", innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);

        RetryDelay = retryDelay;
    }

    public TimeSpan RetryDelay { get; }
}
