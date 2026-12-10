using System;
using Bastion.Contracts.MatchHistory;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeMatchHistoryService : IMatchHistoryService
{
    public FakeMatchHistoryService()
    {
        PageAnswer = new MatchHistoryPage { Entries = [] };
    }

    public MatchHistoryPage PageAnswer { get; set; }

    public Exception? Failure { get; set; }

    public string? ReceivedSessionToken { get; private set; }

    public MatchHistorySelection? ReceivedSelection { get; private set; }

    public MatchHistoryPage ListMatchHistory(string? sessionToken, MatchHistorySelection? selection)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedSelection = selection;
        FakeFailure.ThrowIfSet(Failure);
        return PageAnswer;
    }
}
