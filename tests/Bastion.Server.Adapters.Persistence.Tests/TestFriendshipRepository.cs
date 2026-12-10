using System;
using Bastion.Domain.Friends;
using Xunit;

namespace Bastion.Server.Adapters.Persistence.Tests;

public sealed class TestFriendshipRepository
{
    private static readonly DateTime _befriendedAt = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);

    private readonly BastionDatabase _database;
    private readonly int _firstAccountId;
    private readonly int _secondAccountId;

    public TestFriendshipRepository(BastionDatabase database)
    {
        _database = database;
        _firstAccountId = database.SaveAccount(AccountSampleFactory.Create());
        _secondAccountId = database.SaveAccount(AccountSampleFactory.Create());
    }

    [Fact]
    public void Remove_SavedFriendship_ReturnsTrue()
    {
        SaveFriendship();
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);

        bool isRemoved = unitOfWork.Friendships.Remove(_secondAccountId, _firstAccountId);

        Assert.True(isRemoved);
    }

    [Fact]
    public void Remove_SavedFriendship_LeavesNoFriends()
    {
        SaveFriendship();
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);

        unitOfWork.Friendships.Remove(_firstAccountId, _secondAccountId);

        Assert.Empty(unitOfWork.Friendships.ListFriendAccountIds(_firstAccountId));
    }

    [Fact]
    public void Remove_NoFriendship_ReturnsFalse()
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);

        bool isRemoved = unitOfWork.Friendships.Remove(_firstAccountId, _secondAccountId);

        Assert.False(isRemoved);
    }

    private void SaveFriendship()
    {
        using BastionDbContext context = _database.CreateContext();
        context.Friendships.Add(new Friendship(_firstAccountId, _secondAccountId, _befriendedAt));
        context.SaveChanges();
    }
}
