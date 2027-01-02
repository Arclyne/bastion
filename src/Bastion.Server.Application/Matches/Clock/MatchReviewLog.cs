using System;
using System.Threading;

namespace Bastion.Server.Application.Matches.Clock;

public sealed class MatchReviewLog : IMatchReviewLog
{
    private const int LongestGapSeconds = 5;
    private const long NoReviewTicks = 0;

    private long _lastReviewTicks = NoReviewTicks;

    public static TimeSpan LongestGap { get; } = TimeSpan.FromSeconds(LongestGapSeconds);

    public void RecordReview(DateTime reviewedAt)
    {
        Interlocked.Exchange(ref _lastReviewTicks, reviewedAt.Ticks);
    }

    public bool HasFallenBehind(DateTime now)
    {
        long lastReviewTicks = Interlocked.Read(ref _lastReviewTicks);
        if (lastReviewTicks == NoReviewTicks)
        {
            return false;
        }

        long gapTicks = now.Ticks - lastReviewTicks;
        return gapTicks > LongestGap.Ticks;
    }
}
