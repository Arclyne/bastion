using System;
using Bastion.Domain.Common;
using Bastion.Domain.Matchmaking;
using Bastion.Server.Application.Matchmaking;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeMatchmakingPool : IMatchmakingPool
{
    private const int NoAccountId = 0;

    public bool RemovedAnswer { get; set; }

    public int ReceivedRemovedAccountId { get; private set; } = NoAccountId;

    public int RemoveCallCount { get; private set; }

    public bool TryAdd(MatchSearch matchSearch)
    {
        throw FakeUnsupportedCall.Create(nameof(TryAdd));
    }

    public bool TryRemove(int accountId)
    {
        RemoveCallCount++;
        ReceivedRemovedAccountId = accountId;
        return RemovedAnswer;
    }

    public bool IsSearching(int accountId)
    {
        throw FakeUnsupportedCall.Create(nameof(IsSearching));
    }

    public Lookup<DateTime> FindSearchStart(int accountId)
    {
        throw FakeUnsupportedCall.Create(nameof(FindSearchStart));
    }

    public bool IsAwaitingPresence(int accountId)
    {
        throw FakeUnsupportedCall.Create(nameof(IsAwaitingPresence));
    }

    public void ConfirmPresence(int accountId, DateTime now)
    {
        throw FakeUnsupportedCall.Create(nameof(ConfirmPresence));
    }

    public PoolReview Review(DateTime now)
    {
        throw FakeUnsupportedCall.Create(nameof(Review));
    }
}
