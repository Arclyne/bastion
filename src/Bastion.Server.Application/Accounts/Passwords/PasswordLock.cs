using System;
using Bastion.Domain.Accounts;
using Bastion.Server.Application.Common;

namespace Bastion.Server.Application.Accounts.Passwords;

public static class PasswordLock
{
    public static void Acquire(Account account, IUnitOfWork unitOfWork)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        byte[]? checkedHash = account.PasswordHash;
        unitOfWork.Accounts.LockAndReload(account);
        bool isSamePassword = account.PasswordHash.AsSpan().SequenceEqual(checkedHash);
        if (!isSamePassword)
        {
            throw new ConcurrentChangeException("The password changed while it was being checked.");
        }
    }
}
