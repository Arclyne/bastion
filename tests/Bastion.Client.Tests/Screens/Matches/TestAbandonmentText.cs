using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Screens.Matches;
using Bastion.Client.Screens.Matches.Abandonment;
using Bastion.Client.Tests.Localization;
using Bastion.Domain.Matches;
using Xunit;

namespace Bastion.Client.Tests.Screens.Matches;

[Collection(nameof(GlobalCultureCollectionDefinition))]
public sealed class TestAbandonmentText : IDisposable
{
    private const string GuestNickname = "Guest#7";
    private const string SpanishGuestName = "Invitado#7";
    private const string SpanishCultureName = "es-MX";

    private readonly CultureInfo _originalUiCulture = CultureInfo.CurrentUICulture;
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public void Dispose()
    {
        CultureInfo.CurrentUICulture = _originalUiCulture;
        CultureInfo.CurrentCulture = _originalCulture;
    }

    [Fact]
    public void DescribePendingConsequence_GuestRivalInSpanish_WritesInvitado()
    {
        UseCulture(SpanishCultureName);
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithRival(Match.FirstTurnOrder, GuestNickname);
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchAbandonConfirmDuelFormat,
            SpanishGuestName);

        string consequenceText = AbandonmentText.DescribePendingConsequence(joinedMatch);

        Assert.Equal(expectedText, consequenceText);
    }

    private static void UseCulture(string cultureName)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
    }
}
