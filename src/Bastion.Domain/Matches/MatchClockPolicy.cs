using System;
using System.Collections.Generic;
using System.Linq;

namespace Bastion.Domain.Matches;

public static class MatchClockPolicy
{
    public const int OpeningDelaySeconds = 3;

    public static TimeSpan OpeningDelay { get; } = TimeSpan.FromSeconds(OpeningDelaySeconds);

    public static IReadOnlyList<byte> ClockMinuteOptions { get; } = [3, 5, 10];

    public static bool IsOfferedClock(byte clockMinutes)
    {
        return ClockMinuteOptions.Contains(clockMinutes);
    }
}
