using System;
using System.Threading.Tasks;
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

    private readonly IAccountSettingsClient _accountSettings = Substitute.For<IAccountSettingsClient>();
    private readonly PasswordChangeViewModel _viewModel;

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
    public async Task Save_ConnectionLost_ShowsAnError()
    {
        _accountSettings.ChangePassword(default!, default!, default!).ThrowsForAnyArgs(new ConnectionLostException());
        FillForm(CurrentPassword, NewPassword, NewPassword);

        await _viewModel.Save();

        Assert.Equal(NoticeTone.Error, _viewModel.NoticeTone);
    }

    [Fact]
    public void Cancel_FilledForm_ClearsIt()
    {
        FillForm(CurrentPassword, NewPassword, NewPassword);

        _viewModel.Cancel();

        Assert.Equal(string.Empty, _viewModel.NewPassword);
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
