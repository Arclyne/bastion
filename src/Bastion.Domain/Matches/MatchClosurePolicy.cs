using System;

namespace Bastion.Domain.Matches;

public static class MatchClosurePolicy
{
    public const int FirstFailedAttemptCount = 1;

    private const int FirstRetryDelaySeconds = 1;
    private const int QuickRetryCount = 5;
    private const int SlowRetryDelaySeconds = 60;
    private const double RetryDelayGrowthFactor = 2;

    public static TimeSpan GetRetryDelay(int failedAttemptCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(failedAttemptCount, FirstFailedAttemptCount);

        if (failedAttemptCount > QuickRetryCount)
        {
            return TimeSpan.FromSeconds(SlowRetryDelaySeconds);
        }

        int growthStepCount = failedAttemptCount - FirstFailedAttemptCount;
        double retryDelaySeconds = FirstRetryDelaySeconds * Math.Pow(RetryDelayGrowthFactor, growthStepCount);
        return TimeSpan.FromSeconds(retryDelaySeconds);
    }
}
