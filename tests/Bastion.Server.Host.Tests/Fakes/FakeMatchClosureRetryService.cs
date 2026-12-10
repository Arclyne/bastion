using System;
using Bastion.Server.Application.Matches.Closure;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeMatchClosureRetryService : IMatchClosureRetryService
{
    public DateTime ReceivedNow { get; private set; }

    public int RetryCallCount { get; private set; }

    public void RetryDueClosures(DateTime now)
    {
        RetryCallCount++;
        ReceivedNow = now;
    }
}
