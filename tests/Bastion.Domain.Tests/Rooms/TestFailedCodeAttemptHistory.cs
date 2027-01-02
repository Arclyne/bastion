using System;
using Bastion.Domain.Rooms;
using Xunit;

namespace Bastion.Domain.Tests.Rooms;

public sealed class TestFailedCodeAttemptHistory
{
    private const int SecondsAfterAttempts = 10;

    private static readonly DateTime _firstAttemptAt = new(2026, 11, 5, 18, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void IsLimitReached_AttemptsBelowLimit_ReturnsFalse()
    {
        const int AttemptsBelowLimit = RoomPolicy.MaximumFailedCodeAttempts - 1;
        FailedCodeAttemptHistory attemptHistory = RecordAttempts(AttemptsBelowLimit);

        bool isLimitReached = attemptHistory.IsLimitReached(_firstAttemptAt);

        Assert.False(isLimitReached);
    }

    [Fact]
    public void IsLimitReached_AttemptsAtLimit_ReturnsTrue()
    {
        FailedCodeAttemptHistory attemptHistory = RecordAttempts(RoomPolicy.MaximumFailedCodeAttempts);

        bool isLimitReached = attemptHistory.IsLimitReached(_firstAttemptAt);

        Assert.True(isLimitReached);
    }

    [Fact]
    public void IsLimitReached_WindowPassedSinceFirstAttempt_ReturnsFalse()
    {
        FailedCodeAttemptHistory attemptHistory = RecordAttempts(RoomPolicy.MaximumFailedCodeAttempts);
        DateTime firstAttemptExpiry = _firstAttemptAt + RoomPolicy.FailedCodeWindow;

        bool isLimitReached = attemptHistory.IsLimitReached(firstAttemptExpiry);

        Assert.False(isLimitReached);
    }

    [Fact]
    public void GetRetryDelay_LimitReached_WaitsUntilFirstAttemptExpires()
    {
        FailedCodeAttemptHistory attemptHistory = RecordAttempts(RoomPolicy.MaximumFailedCodeAttempts);
        var elapsed = TimeSpan.FromSeconds(SecondsAfterAttempts);
        DateTime now = _firstAttemptAt + elapsed;
        TimeSpan expectedDelay = RoomPolicy.FailedCodeWindow - elapsed;

        TimeSpan retryDelay = attemptHistory.GetRetryDelay(now);

        Assert.Equal(expectedDelay, retryDelay);
    }

    [Fact]
    public void Forgive_OneAttemptAtLimit_AllowsAnotherAttempt()
    {
        FailedCodeAttemptHistory attemptHistory = RecordAttempts(RoomPolicy.MaximumFailedCodeAttempts);

        attemptHistory.Forgive(_firstAttemptAt);

        Assert.False(attemptHistory.IsLimitReached(_firstAttemptAt));
    }

    [Fact]
    public void Forgive_OnlyAttempt_LeavesNoAttempts()
    {
        FailedCodeAttemptHistory attemptHistory = RecordAttempts(1);

        attemptHistory.Forgive(_firstAttemptAt);

        Assert.False(attemptHistory.HasAttempts());
    }

    private static FailedCodeAttemptHistory RecordAttempts(int attemptCount)
    {
        var attemptHistory = new FailedCodeAttemptHistory();
        for (int attemptIndex = 0; attemptIndex < attemptCount; attemptIndex++)
        {
            attemptHistory.Record(_firstAttemptAt);
        }

        return attemptHistory;
    }
}
