using System;
using Bastion.Domain.Accounts;

namespace Bastion.Server.Application.Accounts;

public sealed class AccountRestrictedException : Exception
{
    private const int NoLockMinutes = 0;

    public AccountRestrictedException(AccountRestriction restriction, int lockMinutes = NoLockMinutes)
        : base($"The account cannot log in. Restriction={restriction}")
    {
        Restriction = restriction;
        LockMinutes = lockMinutes;
    }

    public AccountRestriction Restriction { get; }

    public int LockMinutes { get; }

    public DateTime? SuspendedUntil { get; private init; }

    public static AccountRestrictedException ForLockedAccount(Account account, DateTime now)
    {
        return ForLock(AccountRestriction.Locked, account, now);
    }

    public static AccountRestrictedException ForLockStarted(Account account, DateTime now)
    {
        return ForLock(AccountRestriction.TooManyAttempts, account, now);
    }

    public static AccountRestrictedException ForSuspension(DateTime? suspendedUntil)
    {
        return new AccountRestrictedException(AccountRestriction.Suspended)
        {
            SuspendedUntil = suspendedUntil,
        };
    }

    private static AccountRestrictedException ForLock(AccountRestriction restriction, Account account, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(account);

        int remainingLockMinutes = account.GetRemainingLockMinutes(now);
        return new AccountRestrictedException(restriction, remainingLockMinutes);
    }
}
