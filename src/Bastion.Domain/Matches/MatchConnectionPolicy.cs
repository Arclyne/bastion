using System;

namespace Bastion.Domain.Matches;

public static class MatchConnectionPolicy
{
    private const int ReturnDelaySeconds = 60;
    private const int MissedEndHours = 24;

    public static TimeSpan ReturnDelay { get; } = TimeSpan.FromSeconds(ReturnDelaySeconds);

    public static TimeSpan MissedEndLifetime { get; } = TimeSpan.FromHours(MissedEndHours);
}
