using System;
using System.Globalization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Screens.MainMenu;
using Bastion.Client.Tests.Fakes;
using Bastion.Client.Tests.Localization;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu;

[Collection(nameof(GlobalCultureCollectionDefinition))]
public sealed class TestMatchSearchViewModelCulture : IDisposable
{
    private const string SessionToken = "session-token";
    private const string Nickname = "pedro_peon";
    private const string PreferredLanguage = "en";
    private const string EnglishCultureName = "en-US";
    private const string SpanishCultureName = "es-MX";
    private const byte ThreeMinutes = 3;

    private static readonly DateTimeOffset _now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);
    private static readonly RankedSearchChoice _fourPlayersChoice = new(RankedGameMode.FourPlayers, ThreeMinutes);

    private readonly CultureInfo _originalUiCulture = CultureInfo.CurrentUICulture;
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;
    private readonly MatchSearchViewModel _viewModel;

    public TestMatchSearchViewModelCulture()
    {
        UseCulture(SpanishCultureName);
        var session = new LoggedInSession(SessionToken, Nickname, PreferredLanguage);
        var searchChoices = new FakeSearchChoiceStore
        {
            StoredChoice = _fourPlayersChoice,
        };
        Func<MatchSearchViewModel> createViewModel = () => new MatchSearchViewModel(
            session,
            new FakeMatchmakingClient(),
            searchChoices,
            new ManualTimeProvider(_now));
        _viewModel = InlineUiContext.CreateViewModel(createViewModel);
    }

    public void Dispose()
    {
        _viewModel.Dispose();
        CultureInfo.CurrentUICulture = _originalUiCulture;
        CultureInfo.CurrentCulture = _originalCulture;
    }

    [Fact]
    public void RefreshChoiceText_AfterLanguageChange_DescribesChoiceInNewLanguage()
    {
        UseCulture(EnglishCultureName);
        string expectedText = RankedModes.Describe(_fourPlayersChoice);

        _viewModel.RefreshChoiceText();

        Assert.Equal(expectedText, _viewModel.ChoiceText);
    }

    private static void UseCulture(string cultureName)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
    }
}
