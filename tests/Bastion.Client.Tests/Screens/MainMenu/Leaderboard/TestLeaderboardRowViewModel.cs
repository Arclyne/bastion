using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Ranking;
using Bastion.Client.Screens.MainMenu.Leaderboard;
using Bastion.Domain.Statistics;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Leaderboard;

public sealed class TestLeaderboardRowViewModel
{
    private const string OwnNickname = "luis_quo";
    private const string RivalNickname = "marta_muros";
    private const int ThirdPosition = 3;
    private const int FourthPosition = 4;
    private const int ThreeMissingMatches = 3;
    private const int OneMissingMatch = 1;
    private const int MatchesThreeShort = RankingPolicy.MinimumQualifyingMatches - ThreeMissingMatches;
    private const int MatchesOneShort = RankingPolicy.MinimumQualifyingMatches - OneMissingMatch;

    [Fact]
    public void Constructor_QualifiedEntry_ShowsPosition()
    {
        RankingEntry entry = RankingEntrySampleFactory.CreateQualified(RivalNickname, ThirdPosition);
        string expectedPosition = ThirdPosition.ToString(CultureInfo.CurrentCulture);

        var row = new LeaderboardRowViewModel(entry, OwnNickname);

        Assert.Equal(expectedPosition, row.PositionText);
    }

    [Fact]
    public void Constructor_QualifiedEntry_ShowsElo()
    {
        RankingEntry entry = RankingEntrySampleFactory.CreateQualified(RivalNickname, ThirdPosition);
        string expectedElo = RankingEntrySampleFactory.QualifiedEloRating.ToString(CultureInfo.CurrentCulture);

        var row = new LeaderboardRowViewModel(entry, OwnNickname);

        Assert.Equal(expectedElo, row.EloText);
    }

    [Fact]
    public void Constructor_QualifiedEntry_HasNoDetail()
    {
        RankingEntry entry = RankingEntrySampleFactory.CreateQualified(RivalNickname, ThirdPosition);

        var row = new LeaderboardRowViewModel(entry, OwnNickname);

        Assert.Empty(row.DetailText);
    }

    [Fact]
    public void Constructor_UnqualifiedEntry_ShowsNoPosition()
    {
        RankingEntry entry = RankingEntrySampleFactory.CreateUnqualified(RivalNickname, MatchesThreeShort);

        var row = new LeaderboardRowViewModel(entry, OwnNickname);

        Assert.Equal(Strings.LeaderboardNoValue, row.PositionText);
    }

    [Fact]
    public void Constructor_UnqualifiedEntry_ShowsNoElo()
    {
        RankingEntry entry = RankingEntrySampleFactory.CreateUnqualified(RivalNickname, MatchesThreeShort);

        var row = new LeaderboardRowViewModel(entry, OwnNickname);

        Assert.Equal(Strings.LeaderboardNoValue, row.EloText);
    }

    [Fact]
    public void Constructor_ThreeMatchesMissing_ShowsMissingMatches()
    {
        RankingEntry entry = RankingEntrySampleFactory.CreateUnqualified(RivalNickname, MatchesThreeShort);
        string expectedDetail = string.Format(
            CultureInfo.CurrentCulture,
            Strings.LeaderboardUnqualifiedFormat,
            ThreeMissingMatches);

        var row = new LeaderboardRowViewModel(entry, OwnNickname);

        Assert.Equal(expectedDetail, row.DetailText);
    }

    [Fact]
    public void Constructor_OneMatchMissing_ShowsOneMatchText()
    {
        RankingEntry entry = RankingEntrySampleFactory.CreateUnqualified(RivalNickname, MatchesOneShort);

        var row = new LeaderboardRowViewModel(entry, OwnNickname);

        Assert.Equal(Strings.LeaderboardUnqualifiedOneMatch, row.DetailText);
    }

    [Fact]
    public void Constructor_QualifiedEntry_HasNoDetailLine()
    {
        RankingEntry entry = RankingEntrySampleFactory.CreateQualified(RivalNickname, ThirdPosition);

        var row = new LeaderboardRowViewModel(entry, OwnNickname);

        Assert.False(row.HasDetail);
    }

    [Fact]
    public void Constructor_UnqualifiedEntry_HasDetailLine()
    {
        RankingEntry entry = RankingEntrySampleFactory.CreateUnqualified(RivalNickname, MatchesThreeShort);

        var row = new LeaderboardRowViewModel(entry, OwnNickname);

        Assert.True(row.HasDetail);
    }

    [Fact]
    public void Constructor_ThirdPosition_IsTopThree()
    {
        RankingEntry entry = RankingEntrySampleFactory.CreateQualified(RivalNickname, ThirdPosition);

        var row = new LeaderboardRowViewModel(entry, OwnNickname);

        Assert.True(row.IsTopThree);
    }

    [Fact]
    public void Constructor_UnqualifiedEntry_IsNotTopThree()
    {
        RankingEntry entry = RankingEntrySampleFactory.CreateUnqualified(RivalNickname, MatchesThreeShort);

        var row = new LeaderboardRowViewModel(entry, OwnNickname);

        Assert.False(row.IsTopThree);
    }

    [Fact]
    public void Constructor_FourthPosition_IsNotTopThree()
    {
        RankingEntry entry = RankingEntrySampleFactory.CreateQualified(RivalNickname, FourthPosition);

        var row = new LeaderboardRowViewModel(entry, OwnNickname);

        Assert.False(row.IsTopThree);
    }

    [Fact]
    public void Constructor_OwnNickname_IsOwn()
    {
        RankingEntry entry = RankingEntrySampleFactory.CreateQualified(OwnNickname, ThirdPosition);

        var row = new LeaderboardRowViewModel(entry, OwnNickname);

        Assert.True(row.IsOwn);
    }

    [Fact]
    public void Constructor_OtherNickname_IsNotOwn()
    {
        RankingEntry entry = RankingEntrySampleFactory.CreateQualified(RivalNickname, ThirdPosition);

        var row = new LeaderboardRowViewModel(entry, OwnNickname);

        Assert.False(row.IsOwn);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public void Constructor_EnglishOrSpanishNickname_KeepsSameNickname(string nickname)
    {
        RankingEntry entry = RankingEntrySampleFactory.CreateQualified(nickname, ThirdPosition);

        var row = new LeaderboardRowViewModel(entry, OwnNickname);

        Assert.Equal(nickname, row.Nickname);
    }

    [Fact]
    public void CreatePending_OwnNickname_ShowsNoPosition()
    {
        var row = LeaderboardRowViewModel.CreatePending(OwnNickname);

        Assert.Equal(Strings.LeaderboardNoValue, row.PositionText);
    }
}
