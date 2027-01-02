using System;
using System.Collections.Generic;

namespace Bastion.Domain.Rooms;

public sealed class FailedCodeAttemptHistory
{
    private readonly List<DateTime> _attemptTimes = [];

    public bool HasAttempts()
    {
        return _attemptTimes.Count > 0;
    }

    public void Record(DateTime attemptedAt)
    {
        ForgetOldAttempts(attemptedAt);
        _attemptTimes.Add(attemptedAt);
    }

    public void Forgive(DateTime attemptedAt)
    {
        _attemptTimes.Remove(attemptedAt);
    }

    public bool IsLimitReached(DateTime now)
    {
        ForgetOldAttempts(now);
        return _attemptTimes.Count >= RoomPolicy.MaximumFailedCodeAttempts;
    }

    public TimeSpan GetRetryDelay(DateTime now)
    {
        if (!IsLimitReached(now))
        {
            return TimeSpan.Zero;
        }

        DateTime retryAt = GetOldestAttemptExpiry();
        TimeSpan retryDelay = retryAt - now;
        return retryDelay;
    }

    private void ForgetOldAttempts(DateTime now)
    {
        while (HasAttempts() && GetOldestAttemptExpiry() <= now)
        {
            _attemptTimes.RemoveAt(0);
        }
    }

    private DateTime GetOldestAttemptExpiry()
    {
        DateTime oldestAttempt = _attemptTimes[0];
        DateTime oldestAttemptExpiry = oldestAttempt + RoomPolicy.FailedCodeWindow;
        return oldestAttemptExpiry;
    }
}
