using Bastion.Domain.Statistics;
using Xunit;

namespace Bastion.Domain.Tests.Statistics;

public sealed class TestRankingPolicy
{
    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void IsQualified_BelowMinimumMatches_ReturnsFalse(int matchesPlayed)
    {
        bool isQualified = RankingPolicy.IsQualified(matchesPlayed);

        Assert.False(isQualified);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(40)]
    public void IsQualified_MinimumOrMoreMatches_ReturnsTrue(int matchesPlayed)
    {
        bool isQualified = RankingPolicy.IsQualified(matchesPlayed);

        Assert.True(isQualified);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(2, 3)]
    [InlineData(5, 0)]
    [InlineData(40, 0)]
    public void CountMissingMatches_MatchesPlayed_ReturnsMatchesLeftToQualify(
        int matchesPlayed,
        int expectedMissingMatches)
    {
        int missingMatches = RankingPolicy.CountMissingMatches(matchesPlayed);

        Assert.Equal(expectedMissingMatches, missingMatches);
    }
}
