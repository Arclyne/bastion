using System;
using Bastion.Domain.Auditing;

namespace Bastion.Server.Application.Accounts.Passwords;

public sealed class PasswordAttempt
{
    public PasswordAttempt(string password, AccessAttempt access, PasswordUse use)
    {
        ArgumentNullException.ThrowIfNull(password);
        ArgumentNullException.ThrowIfNull(access);

        Password = password;
        Access = access;
        Use = use;
    }

    public string Password { get; }

    public AccessAttempt Access { get; }

    public PasswordUse Use { get; }
}
