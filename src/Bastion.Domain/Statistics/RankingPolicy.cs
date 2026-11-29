namespace Bastion.Domain.Statistics;

public static class RankingPolicy
{
    public const int MinimumQualifyingMatches = 5;

    public static bool IsQualified(int matchesPlayed)
    {
        return matchesPlayed >= MinimumQualifyingMatches;
    }
}
