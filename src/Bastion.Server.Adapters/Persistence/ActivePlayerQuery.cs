using System;
using System.Linq;
using Bastion.Domain.Accounts;

namespace Bastion.Server.Adapters.Persistence;

public static class ActivePlayerQuery
{
    public static IQueryable<Account> FilterActivePlayers(this IQueryable<Account> accounts)
    {
        ArgumentNullException.ThrowIfNull(accounts);

        IQueryable<Account> activePlayers = accounts
            .Where(account => account.AccountType == AccountType.Registered)
            .Where(account => account.AccountStatus == AccountStatus.Active);
        return activePlayers;
    }
}
