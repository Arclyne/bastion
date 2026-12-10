using System;
using System.Threading.Tasks;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.Login;
using Bastion.Client.Screens;
using Bastion.Client.Screens.Login;
using Bastion.Client.Tests.Fakes;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bastion.Client.Tests.Screens.Login;

public sealed class TestLoginCodeViewModel
{
    private const string VerificationToken = "verification-token";
    private const string SessionToken = "session-token";
    private const string Nickname = "marta_muros";
    private const string ValidCode = "123456";
    private const string PaddedCode = " 123456 ";
    private const string MalformedCode = "12a456";
    private const int TwoAttemptsLeft = 2;
    private const int NoAttemptsLeft = 0;

    private static readonly DateTime _expiresAt = new(2026, 11, 27, 18, 5, 0, DateTimeKind.Utc);

    private readonly IAccountClient _accounts = Substitute.For<IAccountClient>();
    private readonly INavigator _navigator = Substitute.For<INavigator>();
    private readonly LoginCodeViewModel _viewModel;

    public TestLoginCodeViewModel()
    {
        var session = new LoggedInSession(SessionToken, Nickname, string.Empty);
        _accounts.CompleteLogIn(default!, default!).ReturnsForAnyArgs(session);
        var languages = new FakeLanguageService();
        var pendingVerification = new PendingVerification(VerificationToken, _expiresAt);
        _viewModel = new LoginCodeViewModel(pendingVerification, languages, _accounts, _navigator);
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

        _accounts.DidNotReceiveWithAnyArgs().CompleteLogIn(default!, default!);
    }

    [Fact]
    public async Task Verify_PaddedCode_SendsTheTrimmedCode()
    {
        _viewModel.AuthenticatorCode = PaddedCode;

        await _viewModel.Verify();

        _accounts.Received(1).CompleteLogIn(Arg.Any<PendingVerification>(), ValidCode);
    }

    [Fact]
    public async Task Verify_ValidCode_ShowsTheMainMenu()
    {
        _viewModel.AuthenticatorCode = ValidCode;

        await _viewModel.Verify();

        _navigator.Received(1).ShowMainMenu(Arg.Any<LoggedInSession>());
    }

    [Fact]
    public async Task Verify_WrongCode_ShowsAWarning()
    {
        _accounts.CompleteLogIn(default!, default!)
            .ThrowsForAnyArgs(CreateRejection(LoginCodeRejection.WrongCode, TwoAttemptsLeft));
        _viewModel.AuthenticatorCode = ValidCode;

        await _viewModel.Verify();

        Assert.Equal(NoticeTone.Warning, _viewModel.NoticeTone);
    }

    [Fact]
    public async Task Verify_CodeAlreadyUsed_ClearsTheCode()
    {
        _accounts.CompleteLogIn(default!, default!)
            .ThrowsForAnyArgs(CreateRejection(LoginCodeRejection.CodeAlreadyUsed, TwoAttemptsLeft));
        _viewModel.AuthenticatorCode = ValidCode;

        await _viewModel.Verify();

        Assert.Empty(_viewModel.AuthenticatorCode);
    }

    [Fact]
    public async Task Verify_AttemptsExhausted_EndsTheVerification()
    {
        _accounts.CompleteLogIn(default!, default!)
            .ThrowsForAnyArgs(CreateRejection(LoginCodeRejection.AttemptsExhausted, NoAttemptsLeft));
        _viewModel.AuthenticatorCode = ValidCode;

        await _viewModel.Verify();

        Assert.False(_viewModel.CanVerify);
    }

    [Fact]
    public async Task Verify_ExpiredVerification_EndsTheVerification()
    {
        var cause = new InvalidOperationException();
        _accounts.CompleteLogIn(default!, default!).ThrowsForAnyArgs(new InvalidVerificationException(cause));
        _viewModel.AuthenticatorCode = ValidCode;

        await _viewModel.Verify();

        Assert.True(_viewModel.HasEnded);
    }

    [Fact]
    public void Cancel_PendingLogin_ShowsTheLogin()
    {
        _viewModel.Cancel();

        _navigator.Received(1).ShowLogin();
    }

    private static LoginCodeRejectedException CreateRejection(LoginCodeRejection rejection, int remainingAttempts)
    {
        var cause = new InvalidOperationException();
        return new LoginCodeRejectedException(rejection, remainingAttempts, cause);
    }
}
