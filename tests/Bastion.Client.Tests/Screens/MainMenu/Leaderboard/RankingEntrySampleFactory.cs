using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Ranking;
using Bastion.Domain.Statistics;

namespace Bastion.Client.Tests.Screens.MainMenu.Leaderboard;

public static class RankingEntrySampleFactory
{
    public const short QualifiedEloRating = 1036;

    private const int QualifiedMatchesPlayed = 7;
    private const string FriendCode = "AB2CD9";

    public static RankingEntry CreateQualified(string nickname, int position)
    {
        var player = new PlayerTag(nickname, FriendCode);
        var eloSummary = new EloSummary(QualifiedEloRating, QualifiedMatchesPlayed);
        return new RankingEntry(player, position, eloSummary);
    }

    public static RankingEntry CreateUnqualified(string nickname, int matchesPlayed)
    {
        var player = new PlayerTag(nickname, FriendCode);
        var eloSummary = new EloSummary(ModeStatistic.DefaultEloRating, matchesPlayed);
        return new RankingEntry(player, RankingEntry.NoPosition, eloSummary);
    }
}
