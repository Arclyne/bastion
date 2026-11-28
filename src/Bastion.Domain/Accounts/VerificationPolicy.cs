using System;

namespace Bastion.Domain.Accounts;

public static class VerificationPolicy
{
    private const int TwoFactorMinutes = 5;

    public static TimeSpan TwoFactorLifetime { get; } = TimeSpan.FromMinutes(TwoFactorMinutes);
}
