using System;
using Bastion.Domain.Matches;
using Bastion.Server.Application.Matches.Abandonment;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeMatchAbandonmentService : IMatchAbandonmentService
{
    private const int NoAccountId = 0;
    private const int NoMatchId = 0;
    private const int NoActivePlayers = 0;

    public AbandonmentPreview PreviewAnswer { get; set; } = new()
    {
        IsRanked = false,
        InitialElo = null,
        FinalElo = null,
        Placement = null,
        ActivePlayerCount = NoActivePlayers,
    };

    public Exception? Failure { get; set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public int ReceivedMatchId { get; private set; } = NoMatchId;

    public int ReceivedAccountId { get; private set; } = NoAccountId;

    public DateTime ReceivedNow { get; private set; }

    public int AbandonCallCount { get; private set; }

    public int PreviewCallCount { get; private set; }

    public int SanctionCallCount { get; private set; }

    public void AbandonMatch(string sessionToken, int matchId, DateTime now)
    {
        AbandonCallCount++;
        RecordRequest(sessionToken, matchId, now);
    }

    public void AbandonForSanction(int accountId, DateTime now)
    {
        SanctionCallCount++;
        ReceivedAccountId = accountId;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }

    public AbandonmentPreview PreviewAbandonment(string sessionToken, int matchId, DateTime now)
    {
        PreviewCallCount++;
        RecordRequest(sessionToken, matchId, now);
        return PreviewAnswer;
    }

    private void RecordRequest(string sessionToken, int matchId, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedMatchId = matchId;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }
}
