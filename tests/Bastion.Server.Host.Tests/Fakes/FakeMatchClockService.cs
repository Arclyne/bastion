using System;
using Bastion.Server.Application.Matches.Clock;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeMatchClockService : IMatchClockService
{
    public Exception? Failure { get; set; }

    public DateTime ReceivedExpiryNow { get; private set; }

    public DateTime ReceivedAbsenceNow { get; private set; }

    public int ExpiryCallCount { get; private set; }

    public void ExpireRunOutClocks(DateTime now)
    {
        ExpiryCallCount++;
        ReceivedExpiryNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }

    public void TakeOutAbsentPlayers(DateTime now)
    {
        ReceivedAbsenceNow = now;
    }
}
