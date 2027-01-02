using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;

namespace Bastion.Server.Application.Accounts.TwoFactor;

public sealed class RejectedCode
{
    public RejectedCode(VerificationCode twoFactorStep, Account account, AccessAttempt attempt, bool isFromSettings)
    {
        ArgumentNullException.ThrowIfNull(twoFactorStep);
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(attempt);

        TwoFactorStep = twoFactorStep;
        Account = account;
        Attempt = attempt;
        IsFromSettings = isFromSettings;
    }

    public VerificationCode TwoFactorStep { get; }

    public Account Account { get; }

    public AccessAttempt Attempt { get; }

    public bool IsFromSettings { get; }
}
