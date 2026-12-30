using System;
using System.Reflection;
using Bastion.Domain.Accounts;

namespace Bastion.Server.Application.Tests.Fakes;

public static class FakeAccounts
{
    public static void AssignAccountId(Account account, int accountId)
    {
        ArgumentNullException.ThrowIfNull(account);

        PropertyInfo idProperty = typeof(Account).GetProperty(nameof(Account.AccountId))
            ?? throw new InvalidOperationException("The account has no identifier to assign.");
        idProperty.SetValue(account, accountId);
    }

    public static void MarkDeleted(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);

        PropertyInfo statusProperty = typeof(Account).GetProperty(nameof(Account.AccountStatus))
            ?? throw new InvalidOperationException("The account has no status to assign.");
        statusProperty.SetValue(account, AccountStatus.Deleted);
    }
}
