using System;

namespace Bastion.Client.Networking.Accounts.Settings;

public sealed class PasswordChangeRejectedException : Exception
{
    public PasswordChangeRejectedException(PasswordChangeRejection rejection, Exception innerException)
        : base($"The password was not changed. Rejection={rejection}", innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);

        Rejection = rejection;
    }

    public PasswordChangeRejection Rejection { get; }
}
