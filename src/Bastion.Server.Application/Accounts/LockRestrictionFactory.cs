using System;
using Bastion.Domain.Accounts;

namespace Bastion.Server.Application.Accounts;

public static class LockRestrictionFactory
{
    public static AccountRestrictedException Create(Account account, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(account);

        int remainingLockMinutes = account.GetRemainingLockMinutes(now);
        return new AccountRestrictedException(AccountRestriction.Locked, remainingLockMinutes);
    }
}
