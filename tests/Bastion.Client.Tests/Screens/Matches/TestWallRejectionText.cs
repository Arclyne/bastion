using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Screens.Matches.Walls;
using Bastion.Client.Tests.Localization;
using Bastion.Domain.Matches.Walls;
using Xunit;

namespace Bastion.Client.Tests.Screens.Matches;

[Collection(nameof(GlobalCultureCollectionDefinition))]
public sealed class TestWallRejectionText : IDisposable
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
    public void Describe_WouldBlockGuestInSpanish_WritesInvitado()
    {
        UseCulture(SpanishCultureName);
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchWallWouldBlockFormat,
            SpanishGuestName);

        string rejectionText = WallRejectionText.Describe(WallRejectionReason.WouldBlockPlayer, GuestNickname);

        Assert.Equal(expectedText, rejectionText);
    }

    private static void UseCulture(string cultureName)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
    }
}
