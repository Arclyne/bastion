using System;
using Bastion.Domain.Matches;
using Xunit;

namespace Bastion.Domain.Tests.Matches;

public sealed class TestMatchClosurePolicy
{
    private const int NoFailedAttempts = 0;
    private const int TwoFailedAttempts = 2;
    private const int FiveFailedAttempts = 5;
    private const int SixFailedAttempts = 6;
    private const int TwentyFailedAttempts = 20;

    private static readonly TimeSpan _oneSecond = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan _twoSeconds = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan _sixteenSeconds = TimeSpan.FromSeconds(16);
    private static readonly TimeSpan _oneMinute = TimeSpan.FromMinutes(1);

    [Fact]
    public void GetRetryDelay_FirstFailedAttempt_WaitsOneSecond()
    {
        TimeSpan retryDelay = MatchClosurePolicy.GetRetryDelay(MatchClosurePolicy.FirstFailedAttemptCount);

        Assert.Equal(_oneSecond, retryDelay);
    }

    [Fact]
    public void GetRetryDelay_SecondFailedAttempt_DoublesTheWait()
    {
        TimeSpan retryDelay = MatchClosurePolicy.GetRetryDelay(TwoFailedAttempts);

        Assert.Equal(_twoSeconds, retryDelay);
    }

    [Fact]
    public void GetRetryDelay_LastQuickRetry_WaitsSixteenSeconds()
    {
        TimeSpan retryDelay = MatchClosurePolicy.GetRetryDelay(FiveFailedAttempts);

        Assert.Equal(_sixteenSeconds, retryDelay);
    }

    [Fact]
    public void GetRetryDelay_QuickRetriesUsedUp_WaitsOneMinute()
    {
        TimeSpan retryDelay = MatchClosurePolicy.GetRetryDelay(SixFailedAttempts);

        Assert.Equal(_oneMinute, retryDelay);
    }

    [Fact]
    public void GetRetryDelay_ManyFailedAttempts_StaysAtOneMinute()
    {
        TimeSpan retryDelay = MatchClosurePolicy.GetRetryDelay(TwentyFailedAttempts);

        Assert.Equal(_oneMinute, retryDelay);
    }

    [Fact]
    public void GetRetryDelay_NoFailedAttempt_ThrowsArgumentOutOfRangeException()
    {
        Func<object> getRetryDelay = () => MatchClosurePolicy.GetRetryDelay(NoFailedAttempts);

        Assert.Throws<ArgumentOutOfRangeException>(getRetryDelay);
    }
}
