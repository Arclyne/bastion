using System;

namespace Bastion.Domain.Statistics;

public static class RankingPolicy
{
    public const int MinimumQualifyingMatches = 5;

    public static bool IsQualified(int matchesPlayed)
    {
        return matchesPlayed >= MinimumQualifyingMatches;
    }

    public static int CountMissingMatches(int matchesPlayed)
    {
        int matchGap = MinimumQualifyingMatches - matchesPlayed;
        int missingMatches = Math.Max(matchGap, 0);
        return missingMatches;
    }
}
