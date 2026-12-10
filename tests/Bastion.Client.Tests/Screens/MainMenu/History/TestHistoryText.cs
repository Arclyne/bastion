using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.MatchHistory;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Screens.MainMenu.History;
using Bastion.Client.Tests.Localization;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.History;

[Collection(nameof(GlobalCultureCollectionDefinition))]
public sealed class TestHistoryText : IDisposable
{
    private const string GuestNickname = "Guest#7";
    private const string GuestFriendCode = "GST7QX";
    private const string SpanishGuestName = "Invitado#7";
    private const string SpanishCultureName = "es-MX";
    private const string ZeroEloText = "0";
    private const short NoEloChange = 0;
    private const EndedMatchReason UnknownEndReason = (EndedMatchReason)99;

    private readonly CultureInfo _originalUiCulture = CultureInfo.CurrentUICulture;
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public void Dispose()
    {
        CultureInfo.CurrentUICulture = _originalUiCulture;
        CultureInfo.CurrentCulture = _originalCulture;
    }

    [Fact]
    public void DescribeRivals_GuestRivalInSpanish_WritesInvitado()
    {
        UseCulture(SpanishCultureName);
        var guestRival = new PlayerTag(GuestNickname, GuestFriendCode);
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchHistoryRivalsFormat,
            SpanishGuestName);

        string rivalsText = HistoryText.DescribeRivals([guestRival]);

        Assert.Equal(expectedText, rivalsText);
    }

    [Theory]
    [InlineData(EndedMatchReason.Goal, nameof(Strings.MatchHistoryEndGoal))]
    [InlineData(EndedMatchReason.Timeout, nameof(Strings.MatchHistoryEndTimeout))]
    [InlineData(EndedMatchReason.Draw, nameof(Strings.MatchHistoryEndDraw))]
    [InlineData(EndedMatchReason.Resignation, nameof(Strings.MatchHistoryEndAbandonment))]
    [InlineData(EndedMatchReason.Abandonment, nameof(Strings.MatchHistoryEndAbandonment))]
    [InlineData(EndedMatchReason.Disconnection, nameof(Strings.MatchHistoryEndDisconnection))]
    public void DescribeEnd_KnownEndReason_ReturnsItsText(EndedMatchReason endReason, string expectedKey)
    {
        string? expectedText = Strings.ResourceManager.GetString(expectedKey, Strings.Culture);

        string endText = HistoryText.DescribeEnd(endReason);

        Assert.Equal(expectedText, endText);
    }

    [Fact]
    public void DescribeEnd_UnknownEndReason_ThrowsArgumentOutOfRangeException()
    {
        Action describe = () => HistoryText.DescribeEnd(UnknownEndReason);

        Assert.Throws<ArgumentOutOfRangeException>(describe);
    }

    [Fact]
    public void DescribeElo_WithoutEloChange_SaysNoElo()
    {
        HistoryMatch match = HistoryMatchSampleFactory.CreateWithoutElo(HistoryResult.Won, EndedMatchReason.Disconnection);

        string eloText = HistoryText.DescribeElo(match.Outcome);

        Assert.Equal(Strings.MatchHistoryUnranked, eloText);
    }

    [Fact]
    public void DescribeElo_EloChangeOfZero_ShowsZeroElo()
    {
        string expectedText = string.Format(CultureInfo.CurrentCulture, Strings.MatchHistoryEloFormat, ZeroEloText);
        HistoryMatch match = HistoryMatchSampleFactory.CreateRanked(HistoryResult.Draw, EndedMatchReason.Draw, NoEloChange);

        string eloText = HistoryText.DescribeElo(match.Outcome);

        Assert.Equal(expectedText, eloText);
    }

    private static void UseCulture(string cultureName)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
    }
}
