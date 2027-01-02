using System;

namespace Bastion.Contracts.Sessions;

public static class ConnectionSignal
{
    private const int IntervalSeconds = 15;
    private const int LongestSilenceSeconds = 45;

    public static TimeSpan Interval { get; } = TimeSpan.FromSeconds(IntervalSeconds);

    public static TimeSpan LongestSilence { get; } = TimeSpan.FromSeconds(LongestSilenceSeconds);
}
