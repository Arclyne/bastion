using System;
using Bastion.Domain.Common;
using Bastion.Domain.Friends;
using Bastion.Server.Application.Common;
using Xunit;

namespace Bastion.Server.Adapters.Persistence.Tests;

public sealed class TestFriendRequestRepository
{
    private static readonly DateTime _requestedAt = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);

    private readonly BastionDatabase _database;
    private readonly int _requesterId;
    private readonly int _recipientId;

    public TestFriendRequestRepository(BastionDatabase database)
    {
        _database = database;
        _requesterId = database.SaveAccount(AccountSampleFactory.Create());
        _recipientId = database.SaveAccount(AccountSampleFactory.Create());
        using BastionDbContext context = database.CreateContext();
        context.FriendRequests.Add(new FriendRequest(_requesterId, _recipientId, _requestedAt));
        context.SaveChanges();
    }

    [Fact]
    public void Remove_SavedRequest_DeletesTheRowThroughTheProcedure()
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        FriendRequest request = unitOfWork.FriendRequests.FindBetween(_requesterId, _recipientId).GetValue();
        unitOfWork.FriendRequests.Remove(request);

        unitOfWork.SaveChanges();

        Assert.False(FindRequest().IsFound);
    }

    [Fact]
    public void Remove_RequestDeletedByAnotherCall_ThrowsConcurrentChangeException()
    {
        using BastionDbContext staleContext = _database.CreateContext();
        var staleUnitOfWork = new UnitOfWork(staleContext);
        FriendRequest staleRequest = staleUnitOfWork.FriendRequests.FindBetween(_requesterId, _recipientId).GetValue();
        RemoveRequestInAnotherContext();
        staleUnitOfWork.FriendRequests.Remove(staleRequest);

        Action saveChanges = staleUnitOfWork.SaveChanges;

        Assert.Throws<ConcurrentChangeException>(saveChanges);
    }

    private Lookup<FriendRequest> FindRequest()
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        return unitOfWork.FriendRequests.FindBetween(_requesterId, _recipientId);
    }

    private void RemoveRequestInAnotherContext()
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        FriendRequest request = unitOfWork.FriendRequests.FindBetween(_requesterId, _recipientId).GetValue();
        unitOfWork.FriendRequests.Remove(request);
        unitOfWork.SaveChanges();
    }
}
