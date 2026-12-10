using System;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matchmaking;
using Bastion.Server.Application.Matchmaking;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeMatchSearchService : IMatchSearchService
{
    private const byte NoClock = 0;

    public Exception? Failure { get; set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public SearchChoice ReceivedChoice { get; private set; } = new(GameModeCode.Classic, NoClock);

    public DateTime ReceivedNow { get; private set; }

    public int StartCallCount { get; private set; }

    public int CancelCallCount { get; private set; }

    public int ConfirmCallCount { get; private set; }

    public void StartSearch(string sessionToken, SearchChoice choice, DateTime now)
    {
        StartCallCount++;
        ReceivedChoice = choice;
        RecordRequest(sessionToken, now);
    }

    public void CancelSearch(string sessionToken, DateTime now)
    {
        CancelCallCount++;
        RecordRequest(sessionToken, now);
    }

    public void ConfirmPresence(string sessionToken, DateTime now)
    {
        ConfirmCallCount++;
        RecordRequest(sessionToken, now);
    }

    private void RecordRequest(string sessionToken, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }
}
