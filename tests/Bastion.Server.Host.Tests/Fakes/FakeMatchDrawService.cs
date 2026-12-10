using System;
using Bastion.Server.Application.Matches.Draws;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeMatchDrawService : IMatchDrawService
{
    private const int NoMatchId = 0;

    public Exception? Failure { get; set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public int ReceivedMatchId { get; private set; } = NoMatchId;

    public DrawResponse ReceivedResponse { get; private set; } = new(NoMatchId, IsAccepted: false);

    public DateTime ReceivedNow { get; private set; }

    public int OfferCallCount { get; private set; }

    public int RespondCallCount { get; private set; }

    public void OfferDraw(string sessionToken, int matchId, DateTime now)
    {
        OfferCallCount++;
        ReceivedMatchId = matchId;
        RecordRequest(sessionToken, now);
    }

    public void RespondToDraw(string sessionToken, DrawResponse response, DateTime now)
    {
        RespondCallCount++;
        ReceivedResponse = response;
        RecordRequest(sessionToken, now);
    }

    private void RecordRequest(string sessionToken, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }
}
