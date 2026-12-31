using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.Settings;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens;
using Bastion.Client.Screens.MainMenu.Settings;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Settings;

public sealed class TestPasswordChangeViewModel
{
    private const string SessionToken = "session-token";
    private const string Nickname = "marta_muros";
    private const string PreferredLanguage = "es-MX";
    private const string CurrentPassword = "Secret#2026";
    private const string NewPassword = "Laberinto#77";
    private const string OtherPassword = "Muralla#88";
    private const string WeakPassword = "short";
    private const string PasswordWithNickname = Nickname + "#A1";
    private const int TwoClosedSessions = 2;
    private const int NoReport = -1;
    private const int LockMinutes = 5;

    private readonly IAccountSettingsClient _accountSettings = Substitute.For<IAccountSettingsClient>();
    private readonly PasswordChangeViewModel _viewModel;
    private bool _isOutcomeLost;

    public TestPasswordChangeViewModel()
    {
        var session = new LoggedInSession(SessionToken, Nickname, PreferredLanguage);
        _viewModel = new PasswordChangeViewModel(session, _accountSettings);
    }

    [Fact]
    public void IsNewPasswordFreeOfNickname_PasswordWithNickname_ReturnsFalse()
    {
        _viewModel.NewPassword = PasswordWithNickname;

        bool isFree = _viewModel.IsNewPasswordFreeOfNickname;

        Assert.False(isFree);
    }

    [Fact]
    public async Task Save_EmptyCurrentPassword_MarksItMissing()
    {
        FillForm(string.Empty, NewPassword, NewPassword);

        await _viewModel.Save();

        Assert.True(_viewModel.IsCurrentPasswordMissing);
    }

    [Fact]
    public async Task Save_WeakNewPassword_DoesNotCallTheServer()
    {
        FillForm(CurrentPassword, WeakPassword, WeakPassword);

        await _viewModel.Save();

        _accountSettings.DidNotReceiveWithAnyArgs().ChangePassword(default!, default!, default!);
    }

    [Fact]
    public async Task Save_DifferentConfirmation_MarksTheMismatch()
    {
        FillForm(CurrentPassword, NewPassword, OtherPassword);

        await _viewModel.Save();

        Assert.True(_viewModel.IsConfirmationMismatched);
    }

    [Fact]
    public async Task Save_ValidForm_SendsTheNewPassword()
    {
        FillForm(CurrentPassword, NewPassword, NewPassword);

        await _viewModel.Save();

        _accountSettings.Received(1).ChangePassword(Arg.Any<string>(), Arg.Any<string>(), NewPassword);
    }

    [Fact]
    public async Task Save_ValidForm_ClosesTheDialog()
    {
        FillForm(CurrentPassword, NewPassword, NewPassword);

        await _viewModel.Save();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Save_ValidForm_ReportsTheClosedSessions()
    {
        _accountSettings.ChangePassword(default!, default!, default!).ReturnsForAnyArgs(TwoClosedSessions);
        int reportedCount = NoReport;
        _viewModel.PasswordChanged += (_, e) => reportedCount = e.ClosedSessionCount;
        FillForm(CurrentPassword, NewPassword, NewPassword);

        await _viewModel.Save();

        Assert.Equal(TwoClosedSessions, reportedCount);
    }

    [Fact]
    public async Task Save_WrongPassword_ClearsTheCurrentPassword()
    {
        _accountSettings.ChangePassword(default!, default!, default!)
            .ThrowsForAnyArgs(CreateRejection(PasswordChangeRejection.WrongPassword));
        FillForm(CurrentPassword, NewPassword, NewPassword);

        await _viewModel.Save();

        Assert.Equal(string.Empty, _viewModel.CurrentPassword);
    }

    [Fact]
    public async Task Save_SamePassword_ShowsAWarning()
    {
        _accountSettings.ChangePassword(default!, default!, default!)
            .ThrowsForAnyArgs(CreateRejection(PasswordChangeRejection.SamePassword));
        FillForm(CurrentPassword, NewPassword, NewPassword);

        await _viewModel.Save();

        Assert.Equal(NoticeTone.Warning, _viewModel.NoticeTone);
    }

    [Fact]
    public async Task NewPassword_TypedAfterARejection_RemovesTheNotice()
    {
        _accountSettings.ChangePassword(default!, default!, default!)
            .ThrowsForAnyArgs(CreateRejection(PasswordChangeRejection.SamePassword));
        FillForm(CurrentPassword, NewPassword, NewPassword);
        await _viewModel.Save();

        _viewModel.NewPassword = OtherPassword;

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task CurrentPassword_TypedAfterARejection_RemovesTheNotice()
    {
        _accountSettings.ChangePassword(default!, default!, default!)
            .ThrowsForAnyArgs(CreateRejection(PasswordChangeRejection.WrongPassword));
        FillForm(CurrentPassword, NewPassword, NewPassword);
        await _viewModel.Save();

        _viewModel.CurrentPassword = OtherPassword;

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task NewPasswordConfirmation_TypedAfterARejection_RemovesTheNotice()
    {
        _accountSettings.ChangePassword(default!, default!, default!)
            .ThrowsForAnyArgs(CreateRejection(PasswordChangeRejection.WrongPassword));
        FillForm(CurrentPassword, NewPassword, NewPassword);
        await _viewModel.Save();

        _viewModel.NewPasswordConfirmation = OtherPassword;

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task Save_SessionEnded_RaisesSessionEnded()
    {
        _accountSettings.ChangePassword(default!, default!, default!).ThrowsForAnyArgs(new InvalidSessionException());
        bool isSessionEnded = false;
        _viewModel.SessionEnded += (_, _) => isSessionEnded = true;
        FillForm(CurrentPassword, NewPassword, NewPassword);

        await _viewModel.Save();

        Assert.True(isSessionEnded);
    }

    [Fact]
    public async Task Save_LockStarted_RaisesAccountLocked()
    {
        RestrictChange(AccountRestriction.TooManyAttempts);
        bool isAccountLocked = false;
        _viewModel.AccountLocked += (_, _) => isAccountLocked = true;

        await _viewModel.Save();

        Assert.True(isAccountLocked);
    }

    [Fact]
    public async Task Save_LockStarted_ClosesTheDialog()
    {
        RestrictChange(AccountRestriction.TooManyAttempts);

        await _viewModel.Save();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Save_AccountAlreadyLocked_StaysOpen()
    {
        RestrictChange(AccountRestriction.Locked);

        await _viewModel.Save();

        Assert.True(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Save_AccountAlreadyLocked_SaysForHowLong()
    {
        RestrictChange(AccountRestriction.Locked);
        string expectedMessage = string.Format(
            CultureInfo.CurrentCulture,
            Strings.TwoFactorAccountLockedFormat,
            LockMinutes);

        await _viewModel.Save();

        Assert.Equal(expectedMessage, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Save_ConnectionLost_ReportsTheLostOutcome()
    {
        _accountSettings.ChangePassword(default!, default!, default!).ThrowsForAnyArgs(new ConnectionLostException());
        _viewModel.OutcomeLost += RecordLostOutcome;
        FillForm(CurrentPassword, NewPassword, NewPassword);

        await _viewModel.Save();

        Assert.True(_isOutcomeLost);
    }

    [Fact]
    public async Task Save_ServerError_ReportsTheLostOutcome()
    {
        _accountSettings.ChangePassword(default!, default!, default!).ThrowsForAnyArgs(new ServerErrorException());
        _viewModel.OutcomeLost += RecordLostOutcome;
        FillForm(CurrentPassword, NewPassword, NewPassword);

        await _viewModel.Save();

        Assert.True(_isOutcomeLost);
    }

    [Fact]
    public async Task Save_ConnectionLost_ClosesTheDialog()
    {
        _accountSettings.ChangePassword(default!, default!, default!).ThrowsForAnyArgs(new ConnectionLostException());
        FillForm(CurrentPassword, NewPassword, NewPassword);

        await _viewModel.Save();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Save_PasswordWithEmail_SaysThatTheEmailIsNotAllowed()
    {
        _accountSettings.ChangePassword(default!, default!, default!)
            .ThrowsForAnyArgs(CreateRejection(PasswordChangeRejection.PolicyNotMet));
        FillForm(CurrentPassword, NewPassword, NewPassword);

        await _viewModel.Save();

        Assert.Equal(Strings.PasswordChangePolicyNotMet, _viewModel.NoticeMessage);
    }

    [Fact]
    public void Cancel_FilledForm_ClearsIt()
    {
        FillForm(CurrentPassword, NewPassword, NewPassword);

        _viewModel.Cancel();

        Assert.Equal(string.Empty, _viewModel.NewPassword);
    }

    private void RecordLostOutcome(object? sender, EventArgs e)
    {
        _isOutcomeLost = true;
    }

    private void RestrictChange(AccountRestriction restriction)
    {
        var cause = new InvalidOperationException();
        var rejection = new AccountRestrictedException(restriction, LockMinutes, cause);
        _accountSettings.ChangePassword(default!, default!, default!).ThrowsForAnyArgs(rejection);
        FillForm(CurrentPassword, NewPassword, NewPassword);
    }

    private void FillForm(string currentPassword, string newPassword, string confirmation)
    {
        _viewModel.Open();
        _viewModel.CurrentPassword = currentPassword;
        _viewModel.NewPassword = newPassword;
        _viewModel.NewPasswordConfirmation = confirmation;
    }

    private static PasswordChangeRejectedException CreateRejection(PasswordChangeRejection rejection)
    {
        var cause = new InvalidOperationException();
        return new PasswordChangeRejectedException(rejection, cause);
    }
}
