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

    [Fact]
    public void TakeNextGuestNumber_TwoCalls_ReturnsAHigherNumber()
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        int firstNumber = unitOfWork.Accounts.TakeNextGuestNumber();

        int secondNumber = unitOfWork.Accounts.TakeNextGuestNumber();

        Assert.True(secondNumber > firstNumber);
    }

    [Fact]
    public void SaveChanges_GuestAccount_StoresItWithoutCredentials()
    {
        int accountId = SaveGuest();
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);

        Account guest = unitOfWork.Accounts.FindById(accountId).GetValue();

        Assert.False(guest.HasPassword());
    }

    private int SaveGuest()
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        int guestNumber = unitOfWork.Accounts.TakeNextGuestNumber();
        string friendCode = AccountSampleFactory.CreateRegistration().FriendCode;
        return _database.SaveAccount(Account.CreateGuest(guestNumber, friendCode, _now));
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
