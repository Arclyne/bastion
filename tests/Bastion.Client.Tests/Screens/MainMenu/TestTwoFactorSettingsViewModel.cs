using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.TwoFactor;
using Bastion.Client.Screens.MainMenu.Security;
using Bastion.Client.Tests.Fakes;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu;

public sealed class TestTwoFactorSettingsViewModel : IDisposable
{
    private const string SessionToken = "session-token";
    private const string Nickname = "marta_muros";
    private const string PreferredLanguage = "es-MX";
    private const string Password = "Secret#2026";
    private const string ValidCode = "123456";
    private const string MalformedCode = "12a456";
    private const int TwoAttemptsLeft = 2;
    private const int NoAttemptsLeft = 0;

    private readonly FakeTwoFactorClient _twoFactor = new();
    private readonly TwoFactorSettingsViewModel _viewModel;

    public TestTwoFactorSettingsViewModel()
    {
        var session = new LoggedInSession(SessionToken, Nickname, PreferredLanguage);
        _viewModel = new TwoFactorSettingsViewModel(session, _twoFactor);
    }

    public void Dispose()
    {
        _viewModel.Dispose();
    }

    [Fact]
    public async Task Open_SecondFactorOn_ShowsItOn()
    {
        _twoFactor.IsEnabled = true;

        await _viewModel.Open();

        Assert.True(_viewModel.IsTwoFactorEnabled);
    }

    [Fact]
    public async Task Open_GuestAccount_ShowsRegisteredAccountsOnly()
    {
        _twoFactor.StatusFailure = CreateRejection(TwoFactorRejection.GuestAccount, NoAttemptsLeft);

        await _viewModel.Open();

        Assert.Equal(Strings.RegisteredAccountsOnly, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task BeginChange_SecondFactorOff_AsksForThePassword()
    {
        await _viewModel.Open();

        _viewModel.BeginChange();

        Assert.True(_viewModel.IsPasswordStep);
    }

    [Fact]
    public async Task ConfirmPassword_EmptyPassword_MarksPasswordMissing()
    {
        await OpenAndBeginChange();

        await _viewModel.ConfirmPassword();

        Assert.True(_viewModel.IsPasswordMissing);
    }

    [Fact]
    public async Task ConfirmPassword_TurningOn_ShowsTheQrCode()
    {
        await OpenAndBeginChange();
        _viewModel.Password = Password;

        await _viewModel.ConfirmPassword();

        Assert.True(_viewModel.ShowsQrCode);
    }

    [Fact]
    public async Task ConfirmPassword_TurningOn_KeepsTheSetupUri()
    {
        await OpenAndBeginChange();
        _viewModel.Password = Password;

        await _viewModel.ConfirmPassword();

        Assert.Equal(FakeTwoFactorClient.SetupUri, _viewModel.SetupUri);
    }

    [Fact]
    public async Task ConfirmPassword_TurningOff_AsksForTheCodeWithoutQrCode()
    {
        _twoFactor.IsEnabled = true;
        await OpenAndBeginChange();
        _viewModel.Password = Password;

        await _viewModel.ConfirmPassword();

        Assert.False(_viewModel.ShowsQrCode);
    }

    [Fact]
    public async Task ConfirmPassword_AlreadyOffElsewhere_SkipsTheCode()
    {
        _twoFactor.IsEnabled = true;
        await OpenAndBeginChange();
        _twoFactor.PasswordFailure = CreateRejection(TwoFactorRejection.AlreadyDisabled, NoAttemptsLeft);
        _viewModel.Password = Password;

        await _viewModel.ConfirmPassword();

        Assert.True(_viewModel.IsOverviewStep);
    }

    [Fact]
    public async Task ConfirmCode_TurningOn_TurnsItOn()
    {
        await ReachCodeStep();
        _viewModel.AuthenticatorCode = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.True(_viewModel.IsTwoFactorEnabled);
    }

    [Fact]
    public async Task ConfirmCode_WrongCode_StaysOnTheCode()
    {
        await ReachCodeStep();
        _twoFactor.CodeFailure = CreateRejection(TwoFactorRejection.WrongCode, TwoAttemptsLeft);
        _viewModel.AuthenticatorCode = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.True(_viewModel.IsCodeStep);
    }

    [Fact]
    public async Task ConfirmCode_MalformedCode_MarksCodeMalformed()
    {
        await ReachCodeStep();
        _viewModel.AuthenticatorCode = MalformedCode;

        await _viewModel.ConfirmCode();

        Assert.True(_viewModel.IsCodeMalformed);
    }

    [Fact]
    public async Task Dispose_CodeStep_DropsTheSetupUri()
    {
        await ReachCodeStep();

        _viewModel.Dispose();

        Assert.Empty(_viewModel.SetupUri);
    }

    [Fact]
    public async Task Cancel_CodeStep_ReturnsToOverview()
    {
        await ReachCodeStep();

        _viewModel.Cancel();

        Assert.True(_viewModel.IsOverviewStep);
    }

    [Fact]
    public async Task Close_OpenDialog_ClosesIt()
    {
        await _viewModel.Open();

        _viewModel.Close();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Open_Overview_KeepsTheDialogClosed()
    {
        await _viewModel.Open();

        Assert.False(_viewModel.IsDialogOpen);
    }

    [Fact]
    public async Task BeginChange_SecondFactorOff_OpensTheDialog()
    {
        await _viewModel.Open();

        _viewModel.BeginChange();

        Assert.True(_viewModel.IsDialogOpen);
    }

    [Fact]
    public async Task ConfirmCode_TurningOn_ShowsTheNoticeOutsideTheDialog()
    {
        await ReachCodeStep();
        _viewModel.AuthenticatorCode = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.True(_viewModel.HasOverviewNotice);
    }

    private async Task OpenAndBeginChange()
    {
        await _viewModel.Open();
        _viewModel.BeginChange();
    }

    private async Task ReachCodeStep()
    {
        await OpenAndBeginChange();
        _viewModel.Password = Password;
        await _viewModel.ConfirmPassword();
    }

    private static TwoFactorRejectedException CreateRejection(TwoFactorRejection rejection, int remainingAttempts)
    {
        var cause = new InvalidOperationException();
        return new TwoFactorRejectedException(rejection, remainingAttempts, cause);
    }
}
