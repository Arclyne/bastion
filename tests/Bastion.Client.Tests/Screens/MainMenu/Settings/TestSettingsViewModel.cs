using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.Settings;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens;
using Bastion.Client.Screens.MainMenu.Security;
using Bastion.Client.Screens.MainMenu.Settings;
using Bastion.Client.Tests.Fakes;
using NSubstitute;
using NSubstitute.Core;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Settings;

public sealed class TestSettingsViewModel : IDisposable
{
    private const string SessionToken = "session-token";
    private const string Nickname = "marta_muros";
    private const string PreferredLanguage = "es-MX";
    private const string CurrentPassword = "Secret#2026";
    private const string NewPassword = "Laberinto#77";
    private const string AuthenticatorCode = "123456";
    private const int TwoClosedSessions = 2;
    private const int LockMinutes = 5;
    private const int UnknownCount = -1;
    private const int NoCalls = 0;

    private readonly IAccountSettingsClient _accountSettings = Substitute.For<IAccountSettingsClient>();
    private readonly FakeTwoFactorClient _twoFactor = new();
    private readonly FakeProfileClient _profiles = new();
    private readonly ManualTimeProvider _timeProvider = new(DateTimeOffset.UnixEpoch);
    private readonly FakePhotoDropSource _photoDrops = new();
    private readonly SettingsViewModel _viewModel;
    private int _logoutsAskedAtStart = UnknownCount;

    public TestSettingsViewModel()
    {
        var session = new LoggedInSession(SessionToken, Nickname, PreferredLanguage);
        _viewModel = new SettingsViewModel(
            session,
            _accountSettings,
            _twoFactor,
            _profiles,
            _photoDrops,
            new FakePhotoPreparer(),
            new FakeLanguageService(),
            _timeProvider);
    }

    public void Dispose()
    {
        _viewModel.Dispose();
    }

    [Fact]
    public void Dispose_NoOpenDialog_ReleasesTheTimer()
    {
        _viewModel.Dispose();

        Assert.False(_timeProvider.HasUndisposedTimers());
    }

    [Fact]
    public async Task Dispose_ProfileEditOpen_StopsListeningForPhotos()
    {
        await _viewModel.OpenProfileEdit();

        _viewModel.Dispose();

        Assert.False(_photoDrops.HasListeners);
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
    public async Task SavePasswordChange_LockStarted_RaisesAccountLocked()
    {
        var cause = new InvalidOperationException();
        var rejection = new AccountRestrictedException(AccountRestriction.TooManyAttempts, LockMinutes, cause);
        _accountSettings.ChangePassword(default!, default!, default!).ThrowsForAnyArgs(rejection);
        bool isAccountLocked = false;
        _viewModel.AccountLocked += (_, _) => isAccountLocked = true;
        _viewModel.PasswordChange.Open();
        _viewModel.PasswordChange.CurrentPassword = CurrentPassword;
        _viewModel.PasswordChange.NewPassword = NewPassword;
        _viewModel.PasswordChange.NewPasswordConfirmation = NewPassword;

        await _viewModel.PasswordChange.Save();

        Assert.True(isAccountLocked);
    }

    [Fact]
    public async Task ConfirmTwoFactorPassword_LockStarted_RaisesAccountLocked()
    {
        var cause = new InvalidOperationException();
        _twoFactor.PasswordFailure = new AccountRestrictedException(
            AccountRestriction.TooManyAttempts,
            LockMinutes,
            cause);
        bool isAccountLocked = false;
        _viewModel.AccountLocked += (_, _) => isAccountLocked = true;
        await _viewModel.TwoFactor.Open();
        _viewModel.TwoFactor.BeginChange();
        _viewModel.TwoFactor.Password = CurrentPassword;

        await _viewModel.TwoFactor.ConfirmPassword();

        Assert.True(isAccountLocked);
    }

    [Fact]
    public async Task Open_SessionEndedForTheSecondFactor_RaisesSessionEnded()
    {
        _twoFactor.StatusFailure = new InvalidSessionException();
        bool hasSessionEnded = false;
        _viewModel.SessionEnded += (_, _) => hasSessionEnded = true;

        await _viewModel.Open();

        Assert.True(hasSessionEnded);
    }

    [Fact]
    public async Task BeginTwoFactorChange_StatusKnown_AsksForThePassword()
    {
        await _viewModel.Open();

        await _viewModel.BeginTwoFactorChange();

        Assert.True(_viewModel.TwoFactor.IsPasswordStep);
    }

    [Fact]
    public async Task BeginTwoFactorChange_StatusNotRead_ReadsItAgain()
    {
        _twoFactor.StatusFailure = new ServerUnreachableException();
        await _viewModel.Open();
        _twoFactor.StatusFailure = null;

        await _viewModel.BeginTwoFactorChange();

        Assert.True(_viewModel.TwoFactor.IsStatusKnown);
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
    public async Task ConfirmLogOut_AskedFirst_WarnsBeforeAskingTheServer()
    {
        _viewModel.LogoutStarted += RecordLogoutsAsked;
        await _viewModel.Open();
        _viewModel.AskToLogOut();

        await _viewModel.ConfirmLogOut();

        Assert.Equal(NoCalls, _logoutsAskedAtStart);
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
        await SavePasswordChange();

        Assert.Equal(NoticeTone.Success, _viewModel.NoticeTone);
    }

    [Fact]
    public async Task PasswordChanged_NoOtherSessions_DoesNotMentionThem()
    {
        await SavePasswordChange();

        Assert.Equal(Strings.PasswordChangeSucceededAlone, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task PasswordChanged_OtherSessionsClosed_ShowsTheSameNoticeWithoutTheCount()
    {
        _accountSettings.ChangePassword(default!, default!, default!).ReturnsForAnyArgs(TwoClosedSessions);

        await SavePasswordChange();

        Assert.Equal(Strings.PasswordChangeSucceeded, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task PasswordOutcomeLost_ConnectionLost_SaysWhichPasswordToUse()
    {
        _accountSettings.ChangePassword(default!, default!, default!).ThrowsForAnyArgs(new ConnectionLostException());

        await SavePasswordChange();

        Assert.Equal(Strings.PasswordChangeOutcomeUnknown, _viewModel.NoticeMessage);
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

    [Fact]
    public async Task OpenPasswordChange_TwoFactorNoticeShown_ClearsTheNotice()
    {
        await TurnOnTwoFactor();

        _viewModel.OpenPasswordChange();

        Assert.False(_viewModel.TwoFactor.HasOverviewNotice);
    }

    private async Task TurnOnTwoFactor()
    {
        await _viewModel.Open();
        await _viewModel.BeginTwoFactorChange();
        TwoFactorSettingsViewModel twoFactor = _viewModel.TwoFactor;
        twoFactor.Password = CurrentPassword;
        await twoFactor.ConfirmPassword();
        twoFactor.Code = AuthenticatorCode;
        await twoFactor.ConfirmCode();
    }

    private async Task SavePasswordChange()
    {
        await _viewModel.Open();
        _viewModel.OpenPasswordChange();
        PasswordChangeViewModel passwordChange = _viewModel.PasswordChange;
        passwordChange.CurrentPassword = CurrentPassword;
        passwordChange.NewPassword = NewPassword;
        passwordChange.NewPasswordConfirmation = NewPassword;
        await passwordChange.Save();
    }

    private void RecordLogoutsAsked(object? sender, EventArgs e)
    {
        IEnumerable<ICall> logoutCalls = _accountSettings.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IAccountSettingsClient.LogOut));
        _logoutsAskedAtStart = logoutCalls.Count();
    }
}
