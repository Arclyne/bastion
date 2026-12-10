using System;

namespace Bastion.Client.Networking.Accounts.Login;

public sealed class GuestEntryRejectedException : Exception
{
    public GuestEntryRejectedException(int retryAfterMinutes, Exception innerException)
        : base(
            $"This address reached the limit of guest entries. RetryAfterMinutes={retryAfterMinutes}",
            innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);

        RetryAfterMinutes = retryAfterMinutes;
    }

    public int RetryAfterMinutes { get; }
}
