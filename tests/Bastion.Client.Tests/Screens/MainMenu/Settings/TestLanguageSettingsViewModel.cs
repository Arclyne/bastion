using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.Settings;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Settings;
using Bastion.Client.Tests.Fakes;
using NSubstitute;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Settings;

public sealed class TestLanguageSettingsViewModel
{
    private const string SessionToken = "session-token";
    private const string Nickname = "pedro_peon";
    private const string PreferredLanguage = "en";

    private static readonly SupportedLanguage _spanish = LanguageCatalog.Languages[0];

    private readonly IAccountSettingsClient _accountSettings = Substitute.For<IAccountSettingsClient>();
    private readonly FakeLanguageService _languages = new();
    private readonly LanguageSettingsViewModel _viewModel;

    public TestLanguageSettingsViewModel()
    {
        var session = new LoggedInSession(SessionToken, Nickname, PreferredLanguage);
        _viewModel = new LanguageSettingsViewModel(session, _accountSettings, _languages);
    }

    [Fact]
    public void Constructor_ShowsTheLanguageOnScreen()
    {
        Assert.Equal(LanguageCatalog.English, _viewModel.SelectedLanguage);
    }

    [Fact]
    public async Task ChangeLanguage_OtherLanguage_ShowsItOnScreen()
    {
        await _viewModel.ChangeLanguage(_spanish);

        Assert.Equal(_spanish, _languages.CurrentLanguage);
    }

    [Fact]
    public async Task ChangeLanguage_OtherLanguage_SavesItInTheAccount()
    {
        await _viewModel.ChangeLanguage(_spanish);

        _accountSettings.Received(1).ChangePreferredLanguage(SessionToken, _spanish.AccountLanguageCode);
    }

    [Fact]
    public async Task ChangeLanguage_OtherLanguage_RaisesLanguageChanged()
    {
        bool hasLanguageChanged = false;
        _viewModel.LanguageChanged += (_, _) => hasLanguageChanged = true;

        await _viewModel.ChangeLanguage(_spanish);

        Assert.True(hasLanguageChanged);
    }

    [Fact]
    public async Task ChangeLanguage_SameLanguage_DoesNotCallTheServer()
    {
        await _viewModel.ChangeLanguage(LanguageCatalog.English);

        _accountSettings.DidNotReceiveWithAnyArgs().ChangePreferredLanguage(default!, default!);
    }

    [Fact]
    public async Task ChangeLanguage_LostConnection_Warns()
    {
        ThrowOnSave(new ConnectionLostException(new TimeoutException()));

        await _viewModel.ChangeLanguage(_spanish);

        Assert.True(_viewModel.HasSaveFailed);
    }

    [Fact]
    public async Task ChangeLanguage_LostConnection_KeepsTheLanguageOnScreen()
    {
        ThrowOnSave(new ConnectionLostException(new TimeoutException()));

        await _viewModel.ChangeLanguage(_spanish);

        Assert.Equal(_spanish, _languages.CurrentLanguage);
    }

    [Fact]
    public async Task ChangeLanguage_ClosedSession_RaisesSessionEnded()
    {
        ThrowOnSave(new InvalidSessionException());
        bool hasSessionEnded = false;
        _viewModel.SessionEnded += (_, _) => hasSessionEnded = true;

        await _viewModel.ChangeLanguage(_spanish);

        Assert.True(hasSessionEnded);
    }

    [Fact]
    public async Task Refresh_AfterFailedSave_ClearsTheWarning()
    {
        ThrowOnSave(new ConnectionLostException(new TimeoutException()));
        await _viewModel.ChangeLanguage(_spanish);

        _viewModel.Refresh();

        Assert.False(_viewModel.HasSaveFailed);
    }

    private void ThrowOnSave(Exception failure)
    {
        _accountSettings.WhenForAnyArgs(client => client.ChangePreferredLanguage(default!, default!))
            .Throw(failure);
    }
}
