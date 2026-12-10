using System;
using Bastion.Domain.Common;
using Bastion.Server.Application.Matches.Connection;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeMatchConnectionService : IMatchConnectionService
{
    private const string NoMatchKey = "no-match";
    private const int NoMatchId = 0;
    private const int NoAccountId = 0;

    public Lookup<MatchSnapshot> OngoingAnswer { get; set; } = Lookup.Missing<MatchSnapshot>(NoMatchKey);

    public MatchSnapshot RejoinAnswer { get; set; } = FakeMatches.CreateEmptySnapshot();

    public Exception? Failure { get; set; }

    public Exception? RecoveryFailure { get; set; }

    public int ReceivedDisconnectedAccountId { get; private set; } = NoAccountId;

    public DateTime ReceivedRestartedAt { get; private set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public int ReceivedMatchId { get; private set; } = NoMatchId;

    public DateTime ReceivedNow { get; private set; }

    public int FindCallCount { get; private set; }

    public int RejoinCallCount { get; private set; }

    public void MarkDisconnected(int accountId, DateTime now)
    {
        ReceivedDisconnectedAccountId = accountId;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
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
        ReceivedRestartedAt = restartedAt;
        FakeFailure.ThrowIfSet(RecoveryFailure);
    }

    private void RecordRequest(string sessionToken, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }
}
