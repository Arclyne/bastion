using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Screens.MainMenu;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu;

public sealed class TestRankedModes
{
    private const byte TenMinutes = 10;
    private const string FourMinutesText = "Classic 4";
    private const string UnknownModeText = "Duel 5";
    private const string MissingClockText = "Quick";

    [Fact]
    public void ParseChoice_FormattedChoice_ReturnsTheSameChoice()
    {
        var choice = new RankedSearchChoice(RankedGameMode.FourPlayers, TenMinutes);
        string savedText = RankedModes.FormatChoice(choice);

        RankedSearchChoice parsedChoice = RankedModes.ParseChoice(savedText);

        Assert.Equal(choice, parsedChoice);
    }

    [Theory]
    [InlineData(FourMinutesText)]
    [InlineData(UnknownModeText)]
    [InlineData(MissingClockText)]
    [InlineData("")]
    public void ParseChoice_UnusableText_ReturnsDefaultChoice(string savedText)
    {
        RankedSearchChoice parsedChoice = RankedModes.ParseChoice(savedText);

        Assert.Equal(RankedModes.DefaultChoice, parsedChoice);
    }
}
