using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.Settings;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens;
using Bastion.Client.Screens.MainMenu.Settings;
using Bastion.Client.Tests.Fakes;
using NSubstitute;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Settings;

public sealed class TestSettingsViewModel : IDisposable
{
    private const string SessionToken = "session-token";
    private const string Nickname = "marta_muros";
    private const string PreferredLanguage = "es-MX";
    private const string CurrentPassword = "Secret#2026";
    private const string NewPassword = "Laberinto#77";
    private const int TwoClosedSessions = 2;

    private readonly IAccountSettingsClient _accountSettings = Substitute.For<IAccountSettingsClient>();
    private readonly FakeTwoFactorClient _twoFactor = new();
    private readonly FakeProfileClient _profiles = new();
    private readonly SettingsViewModel _viewModel;

    public TestSettingsViewModel()
    {
        var session = new LoggedInSession(SessionToken, Nickname, PreferredLanguage);
        _viewModel = new SettingsViewModel(
            session,
            _accountSettings,
            _twoFactor,
            _profiles,
            new FakePhotoDropSource(),
            new FakePhotoPreparer(),
            new FakeLanguageService());
    }

    public void Dispose()
    {
        _viewModel.Dispose();
    }

    [Fact]
    public async Task Open_SecondFactorOn_ShowsItOnTheRow()
    {
        _twoFactor.IsEnabled = true;

        await _viewModel.Open();

        Assert.True(_viewModel.TwoFactor.IsTwoFactorEnabled);
    }

    [Fact]
    public async Task Open_AfterChoosingLanguage_ShowsTheAccountSection()
    {
        _viewModel.SelectSection(SettingsSection.Language);

        await _viewModel.Open();

        Assert.True(_viewModel.IsAccountSectionSelected);
    }

    [Fact]
    public void SelectSection_Language_ShowsTheLanguageSection()
    {
        _viewModel.SelectSection(SettingsSection.Language);

        Assert.True(_viewModel.IsLanguageSectionSelected);
    }

    [Fact]
    public async Task LanguageSessionClosed_RaisesSessionEnded()
    {
        _accountSettings.WhenForAnyArgs(client => client.ChangePreferredLanguage(default!, default!))
            .Throw(new InvalidSessionException());
        bool hasSessionEnded = false;
        _viewModel.SessionEnded += (_, _) => hasSessionEnded = true;

        await _viewModel.Language.ChangeLanguage(LanguageCatalog.Languages[0]);

        Assert.True(hasSessionEnded);
    }

    [Fact]
    public async Task ConfirmLogOut_AskedFirst_ClosesTheSessionOnTheServer()
    {
        await _viewModel.Open();
        _viewModel.AskToLogOut();

        await _viewModel.ConfirmLogOut();

        _accountSettings.ReceivedWithAnyArgs(1).LogOut(default!);
    }

    [Fact]
    public async Task ConfirmLogOut_ServerFails_StillLogsOut()
    {
        _accountSettings.WhenForAnyArgs(settings => settings.LogOut(default!)).Throw(new ServerErrorException());
        bool isLoggedOut = false;
        _viewModel.LoggedOut += (_, _) => isLoggedOut = true;
        await _viewModel.Open();
        _viewModel.AskToLogOut();

        await _viewModel.ConfirmLogOut();

        Assert.True(isLoggedOut);
    }

    [Fact]
    public async Task ConfirmLogOut_NotAsked_DoesNothing()
    {
        await _viewModel.Open();

        await _viewModel.ConfirmLogOut();

        _accountSettings.DidNotReceiveWithAnyArgs().LogOut(default!);
    }

    [Fact]
    public async Task PasswordChanged_NoOtherSessions_ShowsASuccessNotice()
    {
        await _viewModel.Open();
        _viewModel.OpenPasswordChange();
        PasswordChangeViewModel passwordChange = _viewModel.PasswordChange;
        passwordChange.CurrentPassword = CurrentPassword;
        passwordChange.NewPassword = NewPassword;
        passwordChange.NewPasswordConfirmation = NewPassword;

        await passwordChange.Save();

        Assert.Equal(NoticeTone.Success, _viewModel.NoticeTone);
    }

    [Fact]
    public async Task PasswordChanged_OtherSessionsClosed_ShowsTheSameNoticeWithoutTheCount()
    {
        _accountSettings.ChangePassword(default!, default!, default!).ReturnsForAnyArgs(TwoClosedSessions);
        await _viewModel.Open();
        _viewModel.OpenPasswordChange();
        PasswordChangeViewModel passwordChange = _viewModel.PasswordChange;
        passwordChange.CurrentPassword = CurrentPassword;
        passwordChange.NewPassword = NewPassword;
        passwordChange.NewPasswordConfirmation = NewPassword;

        await passwordChange.Save();

        Assert.Equal(Strings.PasswordChangeSucceeded, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task CloseOpenDialog_LogoutAsked_ClosesTheLogoutDialog()
    {
        await _viewModel.Open();
        _viewModel.AskToLogOut();

        _viewModel.CloseOpenDialog();

        Assert.False(_viewModel.IsLogoutDialogOpen);
    }

    [Fact]
    public async Task Close_PasswordDialogOpen_ClosesEverything()
    {
        await _viewModel.Open();
        _viewModel.OpenPasswordChange();

        _viewModel.Close();

        Assert.False(_viewModel.PasswordChange.IsOpen);
    }
}
