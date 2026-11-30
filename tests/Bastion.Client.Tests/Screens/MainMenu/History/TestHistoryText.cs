using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Friends;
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

    private static void UseCulture(string cultureName)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
    }
}
