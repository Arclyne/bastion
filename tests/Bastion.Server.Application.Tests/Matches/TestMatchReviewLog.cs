using System;
using Bastion.Server.Application.Matches.Clock;
using Xunit;

namespace Bastion.Server.Application.Tests.Matches;

public sealed class TestMatchReviewLog
{
    private static readonly DateTime _reviewedAt = new(2027, 1, 1, 18, 0, 0, DateTimeKind.Utc);

    private readonly MatchReviewLog _reviewLog = new();

    [Fact]
    public void HasFallenBehind_NeverReviewed_ReturnsFalse()
    {
        Assert.False(_reviewLog.HasFallenBehind(_reviewedAt));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void HasFallenBehind_TimeAroundTheLongestGap_ReturnsWhetherItWasExceeded(
        long ticksPastTheGap,
        bool expectedHasFallenBehind)
    {
        _reviewLog.RecordReview(_reviewedAt);
        DateTime now = (_reviewedAt + MatchReviewLog.LongestGap).AddTicks(ticksPastTheGap);

        bool hasFallenBehind = _reviewLog.HasFallenBehind(now);

        Assert.Equal(expectedHasFallenBehind, hasFallenBehind);
    }

    [Fact]
    public void RecordReview_AfterFallingBehind_CatchesUp()
    {
        _reviewLog.RecordReview(_reviewedAt);
        DateTime muchLater = _reviewedAt.AddMinutes(1);

        _reviewLog.RecordReview(muchLater);

        Assert.False(_reviewLog.HasFallenBehind(muchLater));
    }
}
