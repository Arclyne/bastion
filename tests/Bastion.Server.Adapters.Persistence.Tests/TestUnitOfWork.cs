using System;
using Bastion.Domain.Accounts;
using Bastion.Server.Application.Accounts;
using Xunit;

namespace Bastion.Server.Adapters.Persistence.Tests;

public sealed class TestUnitOfWork
{
    private readonly BastionDatabase _database;

    public TestUnitOfWork(BastionDatabase database)
    {
        _database = database;
    }

    [Theory]
    [InlineData(AccountUniqueField.Nickname)]
    [InlineData(AccountUniqueField.Email)]
    [InlineData(AccountUniqueField.FriendCode)]
    public void SaveChanges_RepeatedUniqueField_ThrowsSameDuplicateField(AccountUniqueField field)
    {
        NewPlayerAccount existing = AccountSampleFactory.CreateRegistration();
        _database.SaveAccount(AccountSampleFactory.Create(existing));
        NewPlayerAccount repeated = RepeatField(field, existing, AccountSampleFactory.CreateRegistration());
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        unitOfWork.Accounts.Add(AccountSampleFactory.Create(repeated));

        Exception? exception = Record.Exception(unitOfWork.SaveChanges);

        Assert.Equal(field, (exception as DuplicateAccountFieldException)?.Field);
    }

    private static NewPlayerAccount RepeatField(
        AccountUniqueField field,
        NewPlayerAccount existing,
        NewPlayerAccount fresh)
    {
        return new NewPlayerAccount
        {
            Nickname = field == AccountUniqueField.Nickname ? existing.Nickname : fresh.Nickname,
            Email = field == AccountUniqueField.Email ? existing.Email : fresh.Email,
            BirthDate = fresh.BirthDate,
            PreferredLanguage = fresh.PreferredLanguage,
            FriendCode = field == AccountUniqueField.FriendCode ? existing.FriendCode : fresh.FriendCode,
            Terms = fresh.Terms,
        };
    }
}
