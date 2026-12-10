using System;

namespace Bastion.Server.Application.Accounts.Passwords;

public sealed record PasswordChange
{
    public PasswordChange(string currentPassword, string newPassword)
    {
        ArgumentNullException.ThrowIfNull(currentPassword);
        ArgumentNullException.ThrowIfNull(newPassword);

        CurrentPassword = currentPassword;
        NewPassword = newPassword;
    }

    public string CurrentPassword { get; }

    public string NewPassword { get; }
}
