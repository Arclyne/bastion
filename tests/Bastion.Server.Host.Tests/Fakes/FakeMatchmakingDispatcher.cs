using System;
using Bastion.Server.Application.Matchmaking;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeMatchmakingDispatcher : IMatchmakingDispatcher
{
    public DateTime ReceivedNow { get; private set; }

    public int ReviewCallCount { get; private set; }

    public void ReviewAndNotify(DateTime now)
    {
        ReviewCallCount++;
        ReceivedNow = now;
    }
}
