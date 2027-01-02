using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using Bastion.Client.Screens.MainMenu.History;
using Bastion.Client.Tests.Localization;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.History;

[Collection(nameof(GlobalCultureCollectionDefinition))]
public sealed class TestRivalOptionViewModel : IDisposable
{
    private const string GuestNickname = "Guest#7";
    private const string SpanishGuestName = "Invitado#7";
    private const string SpanishCultureName = "es-MX";
    private const string EnglishCultureName = "en";

    private readonly CultureInfo _originalUiCulture = CultureInfo.CurrentUICulture;
    private readonly RivalOptionViewModel _option = new();
    private readonly List<string?> _changedProperties = [];

    public void Dispose()
    {
        CultureInfo.CurrentUICulture = _originalUiCulture;
    }

    [Fact]
    public void Show_GuestInSpanish_WritesInvitado()
    {
        CultureInfo.CurrentUICulture = new CultureInfo(SpanishCultureName);

        _option.Show(GuestNickname);

        Assert.Equal(SpanishGuestName, _option.DisplayName);
    }

    [Fact]
    public void Show_SameGuestInAnotherLanguage_AnnouncesTheName()
    {
        CultureInfo.CurrentUICulture = new CultureInfo(SpanishCultureName);
        _option.Show(GuestNickname);
        CultureInfo.CurrentUICulture = new CultureInfo(EnglishCultureName);
        _option.PropertyChanged += RecordChange;

        _option.Show(GuestNickname);

        Assert.Contains(nameof(_option.DisplayName), _changedProperties);
    }

    private void RecordChange(object? sender, PropertyChangedEventArgs e)
    {
        _changedProperties.Add(e.PropertyName);
    }
}
