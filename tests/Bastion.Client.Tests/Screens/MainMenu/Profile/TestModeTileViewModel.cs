using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Ranking;
using Bastion.Client.Screens.MainMenu.Profile;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Profile;

public sealed class TestModeTileViewModel
{
    private const short ClassicElo = 1016;
    private const int OneMatch = 1;
    private const int OneWin = 1;
    private const int FullWinPercentage = 100;

    [Fact]
    public void Show_OneMatchPlayed_SaysOneMatch()
    {
        var viewModel = new ModeTileViewModel(RankingGameMode.Classic, nameof(Strings.PlayerCardModeClassic));
        var record = new ModeRecord(RankingGameMode.Classic, ClassicElo, new MatchTally(OneMatch, OneWin));
        string expectedSummary = string.Format(
            CultureInfo.CurrentCulture,
            Strings.PlayerCardOneMatchSummaryFormat,
            FullWinPercentage);

        viewModel.Show(record);

        Assert.Equal(expectedSummary, viewModel.SummaryText);
    }
}
