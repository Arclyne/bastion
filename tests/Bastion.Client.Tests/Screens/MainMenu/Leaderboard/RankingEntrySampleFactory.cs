using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Ranking;
using Bastion.Domain.Profiles;
using Bastion.Domain.Statistics;

namespace Bastion.Client.Tests.Screens.MainMenu.Leaderboard;

public static class RankingEntrySampleFactory
{
    public const short QualifiedEloRating = 1036;

    private const int QualifiedMatchesPlayed = 7;
    private const string FriendCode = "AB2CD9";

    public static RankingEntry CreateQualified(string nickname, int position)
    {
        var avatar = new PlayerAvatar(ProfilePolicy.FirstIconId, string.Empty);
        return CreateQualified(nickname, avatar, position);
    }

    public static RankingEntry CreateQualified(string nickname, PlayerAvatar avatar, int position)
    {
        var player = new PlayerTag(nickname, FriendCode);
        var eloSummary = new EloSummary(QualifiedEloRating, QualifiedMatchesPlayed);
        return new RankingEntry(player, avatar, position, eloSummary);
    }

    public static RankingEntry CreateUnqualified(string nickname, int matchesPlayed)
    {
        var player = new PlayerTag(nickname, FriendCode);
        var avatar = new PlayerAvatar(ProfilePolicy.FirstIconId, string.Empty);
        var eloSummary = new EloSummary(ModeStatistic.DefaultEloRating, matchesPlayed);
        return new RankingEntry(player, avatar, RankingEntry.NoPosition, eloSummary);
    }
}
