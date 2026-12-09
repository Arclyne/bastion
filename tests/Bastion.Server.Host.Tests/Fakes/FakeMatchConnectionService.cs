using System;
using Bastion.Domain.Common;
using Bastion.Server.Application.Matches.Connection;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeMatchConnectionService : IMatchConnectionService
{
    private const string NoMatchKey = "no-match";
    private const int NoMatchId = 0;

    public Lookup<MatchSnapshot> OngoingAnswer { get; set; } = Lookup.Missing<MatchSnapshot>(NoMatchKey);

    public MatchSnapshot RejoinAnswer { get; set; } = FakeMatches.CreateEmptySnapshot();

    public Exception? Failure { get; set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public int ReceivedMatchId { get; private set; } = NoMatchId;

    public DateTime ReceivedNow { get; private set; }

    public int FindCallCount { get; private set; }

    public int RejoinCallCount { get; private set; }

    public void MarkDisconnected(int accountId, DateTime now)
    {
        throw FakeUnsupportedCall.Create(nameof(MarkDisconnected));
    }

    public Lookup<MatchSnapshot> FindOngoingMatch(string sessionToken, DateTime now)
    {
        FindCallCount++;
        RecordRequest(sessionToken, now);
        return OngoingAnswer;
    }

    public MatchSnapshot RejoinMatch(string sessionToken, int matchId, DateTime now)
    {
        RejoinCallCount++;
        ReceivedMatchId = matchId;
        RecordRequest(sessionToken, now);
        return RejoinAnswer;
    }

    public void RecoverMatchesAfterRestart(DateTime restartedAt)
    {
        throw FakeUnsupportedCall.Create(nameof(RecoverMatchesAfterRestart));
    }

    private void RecordRequest(string sessionToken, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }
}
