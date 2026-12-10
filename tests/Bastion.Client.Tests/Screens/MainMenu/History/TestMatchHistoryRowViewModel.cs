using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Networking.MatchHistory;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Screens.MainMenu.History;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.History;

public sealed class TestMatchHistoryRowViewModel
{
    private const short LostElo = -12;

    [Fact]
    public void Create_WinAtGoal_SaysWin()
    {
        HistoryMatch match = HistoryMatchSampleFactory.CreateRanked(
            HistoryResult.Won,
            EndedMatchReason.Goal,
            HistoryMatchSampleFactory.GainedElo);

        var row = new MatchHistoryRowViewModel(match);

        Assert.Equal(Strings.MatchHistoryWon, row.ResultText);
    }

    [Fact]
    public void Create_WinOnTime_SaysWinOnTime()
    {
        HistoryMatch match = HistoryMatchSampleFactory.CreateRanked(
            HistoryResult.Won,
            EndedMatchReason.Timeout,
            HistoryMatchSampleFactory.GainedElo);

        var row = new MatchHistoryRowViewModel(match);

        Assert.Equal(Strings.MatchHistoryWonOnTime, row.ResultText);
    }

    [Fact]
    public void Create_RankedGain_ShowsTheSignedChange()
    {
        HistoryMatch match = HistoryMatchSampleFactory.CreateRanked(
            HistoryResult.Won,
            EndedMatchReason.Goal,
            HistoryMatchSampleFactory.GainedElo);

        var row = new MatchHistoryRowViewModel(match);

        string expectedElo = string.Format(CultureInfo.CurrentCulture, Strings.MatchHistoryEloFormat, "+16");
        Assert.Equal(expectedElo, row.EloText);
    }

    [Fact]
    public void Create_RankedLoss_MarksTheEloAsLost()
    {
        HistoryMatch match = HistoryMatchSampleFactory.CreateRanked(
            HistoryResult.Lost,
            EndedMatchReason.Goal,
            LostElo);

        var row = new MatchHistoryRowViewModel(match);

        Assert.True(row.IsEloLost);
    }

    [Theory]
    [InlineData(HistoryResult.Won, nameof(Strings.MatchHistoryWon))]
    [InlineData(HistoryResult.Lost, nameof(Strings.MatchHistoryLost))]
    [InlineData(HistoryResult.Draw, nameof(Strings.MatchHistoryDraw))]
    public void Create_DisconnectionEnd_SaysThePlainResult(HistoryResult result, string expectedKey)
    {
        string? expectedText = Strings.ResourceManager.GetString(expectedKey, Strings.Culture);
        HistoryMatch match = HistoryMatchSampleFactory.CreateWithoutElo(result, EndedMatchReason.Disconnection);

        var row = new MatchHistoryRowViewModel(match);

        Assert.Equal(expectedText, row.ResultText);
    }

    [Fact]
    public void Create_MatchWithoutElo_SaysNoElo()
    {
        HistoryMatch match = HistoryMatchSampleFactory.CreateWithoutElo(HistoryResult.Draw, EndedMatchReason.Draw);

        var row = new MatchHistoryRowViewModel(match);

        Assert.Equal(Strings.MatchHistoryUnranked, row.EloText);
    }

    [Fact]
    public void Create_OneRival_NamesTheRival()
    {
        HistoryMatch match = HistoryMatchSampleFactory.CreateWithoutElo(HistoryResult.Lost, EndedMatchReason.Goal);

        var row = new MatchHistoryRowViewModel(match);

        string expectedRivals = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchHistoryRivalsFormat,
            HistoryMatchSampleFactory.RivalNickname);
        Assert.Equal(expectedRivals, row.RivalsText);
    }
}
