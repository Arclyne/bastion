using System;
using System.Linq;
using Bastion.Client.Screens;
using Bastion.Domain.Matches;
using Xunit;

namespace Bastion.Client.Tests.Screens;

public sealed class TestReconnectionDelays
{
    private const int FirstAttempt = 0;
    private const int NegativeAttempt = -1;
    private const int ManyAttempts = 40;
    private const int ShortWaitSeconds = 5;

    private static readonly TimeSpan _shortWait = TimeSpan.FromSeconds(ShortWaitSeconds);

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(3, 5)]
    [InlineData(13, 5)]
    [InlineData(14, 10)]
    [InlineData(15, 20)]
    [InlineData(16, 30)]
    [InlineData(17, 30)]
    public void Find_AttemptNumber_ReturnsItsWait(int attemptNumber, int expectedSeconds)
    {
        TimeSpan delay = ReconnectionDelays.Find(attemptNumber);

        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), delay);
    }

    [Fact]
    public void Find_ShortWaits_CoverTheTimeToReturn()
    {
        double shortWaitSeconds = Enumerable.Range(FirstAttempt, ManyAttempts)
            .Select(ReconnectionDelays.Find)
            .TakeWhile(delay => delay <= _shortWait)
            .Sum(delay => delay.TotalSeconds);

        Assert.True(shortWaitSeconds >= MatchConnectionPolicy.ReturnDelay.TotalSeconds);
    }

    [Fact]
    public void Find_NegativeAttempt_Throws()
    {
        Action findDelay = () => ReconnectionDelays.Find(NegativeAttempt);

        Assert.Throws<ArgumentOutOfRangeException>(findDelay);
    }
}
