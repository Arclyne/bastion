using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Screens;
using Bastion.Client.Screens.Login;
using Bastion.Client.Tests.Fakes;
using Xunit;

namespace Bastion.Client.Tests.Screens.Login;

public sealed class TestLoginCodeViewModel
{
    private const string VerificationToken = "verification-token";
    private const string ValidCode = "123456";
    private const string PaddedCode = " 123456 ";
    private const string MalformedCode = "12a456";
    private const int TwoAttemptsLeft = 2;
    private const int NoAttemptsLeft = 0;
    private const int OneLoginShown = 1;

    private static readonly DateTime _expiresAt = new DateTime(2026, 11, 27, 18, 5, 0, DateTimeKind.Utc);

    private readonly FakeAccountClient _accounts = new FakeAccountClient();
    private readonly FakeNavigator _navigator = new FakeNavigator();
    private readonly LoginCodeViewModel _viewModel;

    public TestLoginCodeViewModel()
    {
        var languages = new FakeLanguageService();
        var services = new LoginServices(languages, _accounts);
        var pendingVerification = new PendingVerification(VerificationToken, _expiresAt);
        _viewModel = new LoginCodeViewModel(pendingVerification, services, _navigator);
    }

    [Fact]
    public async Task Verify_EmptyCode_MarksCodeMissing()
    {
        _viewModel.AuthenticatorCode = string.Empty;

        await _viewModel.Verify();

        Assert.True(_viewModel.IsCodeMissing);
    }

    [Fact]
    public async Task Verify_MalformedCode_MarksCodeMalformed()
    {
        _viewModel.AuthenticatorCode = MalformedCode;

        await _viewModel.Verify();

        Assert.True(_viewModel.IsCodeMalformed);
    }

    [Fact]
    public async Task Verify_MalformedCode_SendsNothing()
    {
        _viewModel.AuthenticatorCode = MalformedCode;

        await _viewModel.Verify();

        Assert.Null(_accounts.LastAuthenticatorCode);
    }

    [Fact]
    public async Task Verify_PaddedCode_SendsTheTrimmedCode()
    {
        _viewModel.AuthenticatorCode = PaddedCode;

        await _viewModel.Verify();

        Assert.Equal(ValidCode, _accounts.LastAuthenticatorCode);
    }

    [Fact]
    public async Task Verify_ValidCode_ShowsTheMainMenu()
    {
        _viewModel.AuthenticatorCode = ValidCode;

        await _viewModel.Verify();

        Assert.NotNull(_navigator.LastSession);
    }

    [Fact]
    public async Task Verify_WrongCode_ShowsAWarning()
    {
        _accounts.CodeFailure = CreateRejection(TwoFactorRejection.WrongCode, TwoAttemptsLeft);
        _viewModel.AuthenticatorCode = ValidCode;

        await _viewModel.Verify();

        Assert.Equal(NoticeTone.Warning, _viewModel.NoticeTone);
    }

    [Fact]
    public async Task Verify_CodeAlreadyUsed_ClearsTheCode()
    {
        _accounts.CodeFailure = CreateRejection(TwoFactorRejection.CodeAlreadyUsed, TwoAttemptsLeft);
        _viewModel.AuthenticatorCode = ValidCode;

        await _viewModel.Verify();

        Assert.Empty(_viewModel.AuthenticatorCode);
    }

    [Fact]
    public async Task Verify_AttemptsExhausted_EndsTheVerification()
    {
        _accounts.CodeFailure = CreateRejection(TwoFactorRejection.AttemptsExhausted, NoAttemptsLeft);
        _viewModel.AuthenticatorCode = ValidCode;

        await _viewModel.Verify();

        Assert.False(_viewModel.CanVerify);
    }

    [Fact]
    public async Task Verify_GuestAccount_ShowsRegisteredAccountsOnly()
    {
        _accounts.CodeFailure = CreateRejection(TwoFactorRejection.GuestAccount, NoAttemptsLeft);
        _viewModel.AuthenticatorCode = ValidCode;

        await _viewModel.Verify();

        Assert.Equal(Strings.RegisteredAccountsOnly, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Verify_ExpiredVerification_EndsTheVerification()
    {
        var cause = new InvalidOperationException();
        _accounts.CodeFailure = new InvalidVerificationException(cause);
        _viewModel.AuthenticatorCode = ValidCode;

        await _viewModel.Verify();

        Assert.True(_viewModel.HasEnded);
    }

    [Fact]
    public void Cancel_PendingLogin_ShowsTheLogin()
    {
        _viewModel.Cancel();

        Assert.Equal(OneLoginShown, _navigator.LoginShownCount);
    }

    private static TwoFactorRejectedException CreateRejection(TwoFactorRejection rejection, int remainingAttempts)
    {
        var cause = new InvalidOperationException();
        return new TwoFactorRejectedException(rejection, remainingAttempts, cause);
    }
}
