using System;
using Bastion.Server.Application.Security;

namespace Bastion.Server.Application.Accounts;

public sealed record AccountSecurity
{
    public AccountSecurity(
        IPasswordHasher passwordHasher,
        ISessionTokenGenerator tokenGenerator,
        ITwoFactorVerifier twoFactorVerifier)
    {
        ArgumentNullException.ThrowIfNull(passwordHasher);
        ArgumentNullException.ThrowIfNull(tokenGenerator);
        ArgumentNullException.ThrowIfNull(twoFactorVerifier);

        PasswordHasher = passwordHasher;
        TokenGenerator = tokenGenerator;
        TwoFactorVerifier = twoFactorVerifier;
    }

    public IPasswordHasher PasswordHasher { get; }

    public ISessionTokenGenerator TokenGenerator { get; }

    public ITwoFactorVerifier TwoFactorVerifier { get; }
}
