using System;
using Bastion.Contracts.MatchHistory;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeMatchHistoryService : IMatchHistoryService
{
    public Exception? Failure { get; set; }

    public MatchHistoryPage ListMatchHistory(string? sessionToken, MatchHistorySelection? selection)
    {
        ThrowFailure();
        return new MatchHistoryPage();
    }

    private void ThrowFailure()
    {
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
