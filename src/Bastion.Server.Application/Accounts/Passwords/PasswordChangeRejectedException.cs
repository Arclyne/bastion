using System;

namespace Bastion.Server.Application.Accounts.Passwords;

public sealed class PasswordChangeRejectedException : Exception
{
    public PasswordChangeRejectedException(PasswordChangeRejection rejection)
        : base($"The password was not changed. Rejection={rejection}")
    {
        Rejection = rejection;
    }

    public PasswordChangeRejection Rejection { get; }
}
