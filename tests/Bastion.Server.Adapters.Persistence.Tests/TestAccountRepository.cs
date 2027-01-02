using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;
using Xunit;

namespace Bastion.Server.Adapters.Persistence.Tests;

public sealed class TestAccountRepository
{
    private const string AccentedNicknameStart = "Ámbar_";
    private const string PlainUpperNicknameStart = "AMBAR_";
    private const byte TwoFailures = 2;

    private static readonly DateTime _now = new(2026, 12, 29, 18, 0, 0, DateTimeKind.Utc);

    private readonly BastionDatabase _database;

    public TestAccountRepository(BastionDatabase database)
    {
        _database = database;
    }

    [Fact]
    public void FindByNickname_OtherCaseAndNoAccents_FindsTheAccount()
    {
        NewPlayerAccount registration = AccountSampleFactory.CreateRegistration(AccentedNicknameStart);
        _database.SaveAccount(AccountSampleFactory.Create(registration));
        string searchedNickname = PlainUpperNicknameStart + registration.Nickname[AccentedNicknameStart.Length..];
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);

        Lookup<Account> lookup = unitOfWork.Accounts.FindByNickname(searchedNickname);

        Assert.True(lookup.IsFound);
    }

    [Fact]
    public void LockAndReload_CountedByAnotherRequest_CountsOnTopOfIt()
    {
        NewPlayerAccount registration = AccountSampleFactory.CreateRegistration();
        int accountId = _database.SaveAccount(AccountSampleFactory.Create(registration));
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        Account account = unitOfWork.Accounts.FindById(accountId).GetValue();
        CountFailureElsewhere(accountId);
        Action countFailure = () => CountFailure(unitOfWork, account);

        unitOfWork.RunInTransaction(countFailure);

        Assert.Equal(TwoFailures, account.FailedLoginCount);
    }

    private void CountFailureElsewhere(int accountId)
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        Account account = unitOfWork.Accounts.FindById(accountId).GetValue();
        account.RecordFailedLogin(_now);
        unitOfWork.SaveChanges();
    }

    private static void CountFailure(UnitOfWork unitOfWork, Account account)
    {
        unitOfWork.Accounts.LockAndReload(account);
        account.RecordFailedLogin(_now);
        unitOfWork.SaveChanges();
    }
}
