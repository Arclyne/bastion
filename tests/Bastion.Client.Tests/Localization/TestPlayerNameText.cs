using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Screens;
using Xunit;

namespace Bastion.Client.Tests.Localization;

[Collection(nameof(GlobalCultureCollectionDefinition))]
public sealed class TestPlayerNameText : IDisposable
{
    private const string GuestNickname = "Guest#7";
    private const string SpanishGuestName = "Invitado#7";
    private const string SpanishCultureName = "es-MX";
    private const int NotANickname = 7;

    private readonly CultureInfo _originalUiCulture = CultureInfo.CurrentUICulture;
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public void Dispose()
    {
        CultureInfo.CurrentUICulture = _originalUiCulture;
        CultureInfo.CurrentCulture = _originalCulture;
    }

    [Fact]
    public void Show_GuestNicknameInSpanish_WritesInvitado()
    {
        UseCulture(SpanishCultureName);

        string shownName = PlayerNameText.Show(GuestNickname);

        Assert.Equal(SpanishGuestName, shownName);
    }

    [Theory]
    [InlineData("pedro_peon")]
    [InlineData("Guest#x")]
    [InlineData("Guest#007")]
    public void Show_NotAGuestNickname_KeepsItAsIs(string nickname)
    {
        UseCulture(SpanishCultureName);

        string shownName = PlayerNameText.Show(nickname);

        Assert.Equal(nickname, shownName);
    }

    [Fact]
    public void Convert_GuestNicknameInSpanish_WritesInvitado()
    {
        UseCulture(SpanishCultureName);
        var converter = new PlayerNameConverter();

        object shownName = converter.Convert(GuestNickname, typeof(string), parameter: null);

        Assert.Equal(SpanishGuestName, shownName);
    }

    [Fact]
    public void Convert_NotAString_ReturnsEmptyText()
    {
        var converter = new PlayerNameConverter();

        object shownName = converter.Convert(NotANickname, typeof(string), parameter: null);

        Assert.Equal(string.Empty, shownName);
    }

    private static void UseCulture(string cultureName)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
    }
}
