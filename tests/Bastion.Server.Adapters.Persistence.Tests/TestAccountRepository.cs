using Bastion.Domain.Accounts;
using Bastion.Domain.Common;
using Xunit;

namespace Bastion.Server.Adapters.Persistence.Tests;

public sealed class TestAccountRepository
{
    private const string AccentedNicknameStart = "Ámbar_";
    private const string PlainUpperNicknameStart = "AMBAR_";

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
}
