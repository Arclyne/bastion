using Bastion.Domain.Profiles;
using Xunit;

namespace Bastion.Server.Adapters.Persistence.Tests;

public sealed class TestSocialLinkRepository
{
    private const byte FirstPosition = 1;
    private const byte SecondPosition = 2;
    private const string FirstUrl = "https://www.youtube.com/@marta";
    private const string SecondUrl = "https://www.twitch.tv/marta";

    private readonly BastionDatabase _database;
    private readonly int _accountId;

    public TestSocialLinkRepository(BastionDatabase database)
    {
        _database = database;
        _accountId = database.SaveAccount(AccountSampleFactory.Create());
        using BastionDbContext context = database.CreateContext();
        context.SocialLinks.Add(new SocialLink(_accountId, FirstPosition, FirstUrl));
        context.SocialLinks.Add(new SocialLink(_accountId, SecondPosition, SecondUrl));
        context.SaveChanges();
    }

    [Fact]
    public void RemoveAll_AccountWithLinks_LeavesNoLinks()
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);

        unitOfWork.SocialLinks.RemoveAll(_accountId);

        Assert.Empty(unitOfWork.SocialLinks.ListUrlsByAccount(_accountId));
    }
}
