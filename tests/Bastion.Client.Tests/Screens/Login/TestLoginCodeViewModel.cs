using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.Login;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Screens;
using Bastion.Client.Screens.Login;
using Bastion.Client.Tests.Fakes;
using NSubstitute;
using NSubstitute.Core;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bastion.Client.Tests.Screens.Login;

public sealed class TestLoginCodeViewModel
{
    private const string VerificationToken = "verification-token";
    private const string SessionToken = "session-token";
    private const string Nickname = "marta_muros";
    private const string ValidCode = "123456";
    private const string SpacedCode = "123 456";
    private const string MalformedCode = "12a456";
    private const int TwoAttemptsLeft = 2;
    private const int NoAttemptsLeft = 0;
    private const int NoLockMinutes = 0;
    private const int LockMinutes = 15;
    private const double WaitSecondsWithFraction = 37.2;
    private const int RoundedUpWaitSeconds = 38;

    private static readonly DateTime _expiresAt = new(2026, 11, 27, 18, 5, 0, DateTimeKind.Utc);

    private readonly IAccountClient _accounts = Substitute.For<IAccountClient>();
    private readonly INavigator _navigator = Substitute.For<INavigator>();
    private readonly LoginCodeViewModel _viewModel;
    private bool _canVerifyWhileSending = true;
    private string _buttonTextKeyWhileSending = string.Empty;

    public TestLoginCodeViewModel()
    {
        var session = new LoggedInSession(SessionToken, Nickname, string.Empty);
        _accounts.CompleteLogIn(default!, default!).ReturnsForAnyArgs(session);
        _accounts.CompleteLogInWithEmailCode(default!, default!).ReturnsForAnyArgs(session);
        var languages = new FakeLanguageService();
        var pendingVerification = new PendingVerification(VerificationToken, _expiresAt);
        _viewModel = new LoginCodeViewModel(pendingVerification, Nickname, languages, _accounts, _navigator);
    }

    [Fact]
    public async Task Verify_EmptyCode_MarksCodeMissing()
    {
        _viewModel.Code = string.Empty;

        await _viewModel.Verify();

        Assert.True(_viewModel.IsCodeMissing);
    }

    [Fact]
    public async Task Verify_MalformedCode_MarksCodeMalformed()
    {
        _viewModel.Code = MalformedCode;

        await _viewModel.Verify();

        Assert.True(_viewModel.IsCodeMalformed);
    }

    [Fact]
    public async Task Verify_MalformedCode_SendsNothing()
    {
        _viewModel.Code = MalformedCode;

        await _viewModel.Verify();

        _accounts.DidNotReceiveWithAnyArgs().CompleteLogIn(default!, default!);
    }

    [Fact]
    public async Task Verify_SpacedCode_SendsOnlyTheDigits()
    {
        _viewModel.Code = SpacedCode;

        await _viewModel.Verify();

        _accounts.Received(1).CompleteLogIn(Arg.Any<PendingVerification>(), ValidCode);
    }

    [Fact]
    public async Task Verify_ValidCode_ShowsTheMainMenu()
    {
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        _navigator.Received(1).ShowMainMenu(Arg.Any<LoggedInSession>());
    }

    [Fact]
    public async Task Verify_WrongCode_ShowsAWarning()
    {
        _accounts.CompleteLogIn(default!, default!)
            .ThrowsForAnyArgs(CreateRejection(LoginCodeRejection.WrongCode, TwoAttemptsLeft));
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.Equal(NoticeTone.Warning, _viewModel.NoticeTone);
    }

    [Fact]
    public async Task Verify_CodeAlreadyUsed_ClearsTheCode()
    {
        _accounts.CompleteLogIn(default!, default!)
            .ThrowsForAnyArgs(CreateRejection(LoginCodeRejection.CodeAlreadyUsed, TwoAttemptsLeft));
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.Empty(_viewModel.Code);
    }

    [Fact]
    public async Task Verify_AttemptsExhausted_EndsTheVerification()
    {
        _accounts.CompleteLogIn(default!, default!)
            .ThrowsForAnyArgs(CreateRejection(LoginCodeRejection.AttemptsExhausted, NoAttemptsLeft));
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.False(_viewModel.CanVerify);
    }

    [Fact]
    public async Task Verify_AttemptsExhausted_AsksToLogInAgain()
    {
        _accounts.CompleteLogIn(default!, default!)
            .ThrowsForAnyArgs(CreateRejection(LoginCodeRejection.AttemptsExhausted, NoAttemptsLeft));
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.Equal(Strings.LoginCodeAttemptsExhausted, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Verify_ExpiredVerification_AsksToLogInAgain()
    {
        var cause = new InvalidOperationException();
        _accounts.CompleteLogIn(default!, default!).ThrowsForAnyArgs(new InvalidVerificationException(cause));
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.Equal(Strings.LoginCodeVerificationEnded, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Verify_ExpiredVerification_EndsTheVerification()
    {
        var cause = new InvalidOperationException();
        _accounts.CompleteLogIn(default!, default!).ThrowsForAnyArgs(new InvalidVerificationException(cause));
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.True(_viewModel.HasEnded);
    }

    [Fact]
    public async Task Verify_SuspendedAccount_SaysTheAccountIsSuspended()
    {
        RestrictCompleteLogIn(AccountRestriction.Suspended, NoLockMinutes);
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.Equal(Strings.LoginAccountSanctioned, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Verify_BannedAccount_SaysTheBanIsPermanent()
    {
        RestrictCompleteLogIn(AccountRestriction.Banned, NoLockMinutes);
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.Equal(Strings.SanctionBannedMessage, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Verify_AppWrongCode_ShowsTheAppWarning()
    {
        _accounts.CompleteLogIn(default!, default!)
            .ThrowsForAnyArgs(CreateRejection(LoginCodeRejection.WrongCode, TwoAttemptsLeft));
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.Equal(Strings.TwoFactorWrongCode, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Verify_LockedAccount_EndsTheVerification()
    {
        _accounts.CompleteLogIn(default!, default!).ThrowsForAnyArgs(CreateLock());
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.True(_viewModel.HasEnded);
    }

    [Fact]
    public async Task Verify_LockedAccount_SaysForHowLong()
    {
        _accounts.CompleteLogIn(default!, default!).ThrowsForAnyArgs(CreateLock());
        _viewModel.Code = ValidCode;
        string expectedMessage = string.Format(
            CultureInfo.CurrentCulture,
            Strings.TwoFactorAccountLockedFormat,
            LockMinutes);

        await _viewModel.Verify();

        Assert.Equal(expectedMessage, _viewModel.NoticeMessage);
    }

    [Fact]
    public void CodeSource_NewScreen_IsTheApp()
    {
        TwoFactorCodeSource codeSource = _viewModel.CodeSource;

        Assert.Equal(TwoFactorCodeSource.Authenticator, codeSource);
    }

    [Fact]
    public void HintTextKey_NewScreen_IsTheAppHint()
    {
        string hintTextKey = _viewModel.HintTextKey;

        Assert.Equal(nameof(Strings.TwoFactorCodeHint), hintTextKey);
    }

    [Fact]
    public void EmailCodeButtonTextKey_NewScreen_OffersTheEmail()
    {
        string buttonTextKey = _viewModel.EmailCodeButtonTextKey;

        Assert.Equal(nameof(Strings.TwoFactorEmailCodeButton), buttonTextKey);
    }

    [Fact]
    public void MissingCodeTextKey_NewScreen_AsksForTheAppCode()
    {
        string missingCodeTextKey = _viewModel.MissingCodeTextKey;

        Assert.Equal(nameof(Strings.TwoFactorCodeRequired), missingCodeTextKey);
    }

    [Fact]
    public async Task SendEmailCode_AnyCall_SendsThePendingVerification()
    {
        await _viewModel.SendEmailCode();

        _accounts.Received(1).SendLoginEmailCode(Arg.Is<PendingVerification>(sent => sent.VerificationToken == VerificationToken));
    }

    [Fact]
    public async Task SendEmailCode_SentCode_SwitchesToTheEmail()
    {
        await _viewModel.SendEmailCode();

        Assert.True(_viewModel.IsEmailCode);
    }

    [Fact]
    public async Task SendEmailCode_SentCode_ShowsTheEmailHint()
    {
        await _viewModel.SendEmailCode();

        Assert.Equal(nameof(Strings.TwoFactorEmailCodeSentHint), _viewModel.HintTextKey);
    }

    [Fact]
    public async Task SendEmailCode_SentCode_OffersAnotherCode()
    {
        await _viewModel.SendEmailCode();

        Assert.Equal(nameof(Strings.VerificationResendButton), _viewModel.EmailCodeButtonTextKey);
    }

    [Fact]
    public async Task SendEmailCode_SentCode_AsksForTheEmailCode()
    {
        await _viewModel.SendEmailCode();

        Assert.Equal(nameof(Strings.TwoFactorEmailCodeRequired), _viewModel.MissingCodeTextKey);
    }

    [Fact]
    public async Task SendEmailCode_SentCode_ClearsTheCode()
    {
        _viewModel.Code = ValidCode;

        await _viewModel.SendEmailCode();

        Assert.Empty(_viewModel.Code);
    }

    [Fact]
    public async Task SendEmailCode_FirstCode_ShowsNoNotice()
    {
        await _viewModel.SendEmailCode();

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task SendEmailCode_SecondCode_SaysANewCodeWasSent()
    {
        await _viewModel.SendEmailCode();

        await _viewModel.SendEmailCode();

        Assert.Equal(Strings.VerificationResent, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task SendEmailCode_TooSoon_ShowsTheWaitRoundedUp()
    {
        ThrowNotSent(EmailCodeNotSentReason.TooSoon);
        string expectedMessage = string.Format(
            CultureInfo.CurrentCulture,
            Strings.VerificationResendWaitFormat,
            RoundedUpWaitSeconds);

        await _viewModel.SendEmailCode();

        Assert.Equal(expectedMessage, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task SendEmailCode_TooSoon_ShowsAWarning()
    {
        ThrowNotSent(EmailCodeNotSentReason.TooSoon);

        await _viewModel.SendEmailCode();

        Assert.Equal(NoticeTone.Warning, _viewModel.NoticeTone);
    }

    [Fact]
    public async Task SendEmailCode_WhileSending_BlocksTheVerification()
    {
        _accounts.When(accounts => accounts.SendLoginEmailCode(Arg.Any<PendingVerification>()))
            .Do(RecordWhileSending);

        await _viewModel.SendEmailCode();

        Assert.False(_canVerifyWhileSending);
    }

    [Fact]
    public async Task SendEmailCode_WhileSending_SaysItIsSending()
    {
        _accounts.When(accounts => accounts.SendLoginEmailCode(Arg.Any<PendingVerification>()))
            .Do(RecordWhileSending);

        await _viewModel.SendEmailCode();

        Assert.Equal(nameof(Strings.TwoFactorEmailCodeSending), _buttonTextKeyWhileSending);
    }

    [Fact]
    public async Task SendEmailCode_DeliveryFailed_AsksToTryAgain()
    {
        ThrowNotSent(EmailCodeNotSentReason.DeliveryFailed);

        await _viewModel.SendEmailCode();

        Assert.Equal(Strings.VerificationResendFailed, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task SendEmailCode_NotSent_StaysWithTheApp()
    {
        ThrowNotSent(EmailCodeNotSentReason.DeliveryFailed);

        await _viewModel.SendEmailCode();

        Assert.False(_viewModel.IsEmailCode);
    }

    [Fact]
    public async Task SendEmailCode_DeliveryFailedWithTheEmail_StaysWithTheEmail()
    {
        await _viewModel.SendEmailCode();
        ThrowNotSent(EmailCodeNotSentReason.DeliveryFailed);

        await _viewModel.SendEmailCode();

        Assert.True(_viewModel.IsEmailCode);
    }

    [Fact]
    public async Task SendEmailCode_TooSoonAfterUsingTheApp_ReturnsToTheEmail()
    {
        await _viewModel.SendEmailCode();
        _viewModel.UseAuthenticator();
        ThrowNotSent(EmailCodeNotSentReason.TooSoon);

        await _viewModel.SendEmailCode();

        Assert.True(_viewModel.IsEmailCode);
    }

    [Fact]
    public async Task SendEmailCode_TooSoonAfterUsingTheApp_ClearsTheAppCode()
    {
        await _viewModel.SendEmailCode();
        _viewModel.UseAuthenticator();
        _viewModel.Code = ValidCode;
        ThrowNotSent(EmailCodeNotSentReason.TooSoon);

        await _viewModel.SendEmailCode();

        Assert.Empty(_viewModel.Code);
    }

    [Fact]
    public async Task SendEmailCode_TooSoonWithoutAnEarlierCode_StaysWithTheApp()
    {
        ThrowNotSent(EmailCodeNotSentReason.TooSoon);

        await _viewModel.SendEmailCode();

        Assert.False(_viewModel.IsEmailCode);
    }

    [Fact]
    public async Task SendEmailCode_DeliveryFailedAfterUsingTheApp_StaysWithTheApp()
    {
        await _viewModel.SendEmailCode();
        _viewModel.UseAuthenticator();
        ThrowNotSent(EmailCodeNotSentReason.DeliveryFailed);

        await _viewModel.SendEmailCode();

        Assert.False(_viewModel.IsEmailCode);
    }

    [Fact]
    public async Task SendEmailCode_TooSoonWithTheEmail_KeepsTheTypedCode()
    {
        await _viewModel.SendEmailCode();
        _viewModel.Code = ValidCode;
        ThrowNotSent(EmailCodeNotSentReason.TooSoon);

        await _viewModel.SendEmailCode();

        Assert.Equal(ValidCode, _viewModel.Code);
    }

    [Fact]
    public async Task SendEmailCode_ExpiredVerification_EndsTheVerification()
    {
        var cause = new InvalidOperationException();
        _accounts.When(accounts => accounts.SendLoginEmailCode(Arg.Any<PendingVerification>()))
            .Throw(new InvalidVerificationException(cause));

        await _viewModel.SendEmailCode();

        Assert.True(_viewModel.HasEnded);
    }

    [Fact]
    public async Task SendEmailCode_LockedAccount_EndsTheVerification()
    {
        _accounts.When(accounts => accounts.SendLoginEmailCode(Arg.Any<PendingVerification>()))
            .Throw(CreateLock());

        await _viewModel.SendEmailCode();

        Assert.True(_viewModel.HasEnded);
    }

    [Fact]
    public async Task SendEmailCode_ServerError_ShowsAnError()
    {
        var cause = new InvalidOperationException();
        _accounts.When(accounts => accounts.SendLoginEmailCode(Arg.Any<PendingVerification>()))
            .Throw(new ServerErrorException(cause));

        await _viewModel.SendEmailCode();

        Assert.Equal(NoticeTone.Error, _viewModel.NoticeTone);
    }

    [Fact]
    public async Task SendEmailCode_EndedVerification_SendsNothing()
    {
        var cause = new InvalidOperationException();
        _accounts.CompleteLogIn(default!, default!).ThrowsForAnyArgs(new InvalidVerificationException(cause));
        _viewModel.Code = ValidCode;
        await _viewModel.Verify();

        await _viewModel.SendEmailCode();

        _accounts.DidNotReceiveWithAnyArgs().SendLoginEmailCode(default!);
    }

    [Fact]
    public async Task Verify_EmailCode_SendsTheEmailCode()
    {
        await _viewModel.SendEmailCode();
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        _accounts.Received(1).CompleteLogInWithEmailCode(Arg.Any<PendingVerification>(), ValidCode);
    }

    [Fact]
    public async Task Verify_SpacedEmailCode_SendsOnlyTheDigits()
    {
        await _viewModel.SendEmailCode();
        _viewModel.Code = SpacedCode;

        await _viewModel.Verify();

        _accounts.Received(1).CompleteLogInWithEmailCode(Arg.Any<PendingVerification>(), ValidCode);
    }

    [Fact]
    public async Task Verify_EmailCode_LeavesTheAppAside()
    {
        await _viewModel.SendEmailCode();
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        _accounts.DidNotReceiveWithAnyArgs().CompleteLogIn(default!, default!);
    }

    [Fact]
    public async Task Verify_AcceptedEmailCode_ShowsTheMainMenu()
    {
        await _viewModel.SendEmailCode();
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        _navigator.Received(1).ShowMainMenu(Arg.Any<LoggedInSession>());
    }

    [Fact]
    public async Task Verify_WrongEmailCode_ShowsTheEmailWarning()
    {
        _accounts.CompleteLogInWithEmailCode(default!, default!)
            .ThrowsForAnyArgs(CreateRejection(LoginCodeRejection.WrongCode, TwoAttemptsLeft));
        await _viewModel.SendEmailCode();
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.Equal(Strings.TwoFactorEmailCodeWrong, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Verify_MalformedEmailCode_MarksCodeMalformed()
    {
        await _viewModel.SendEmailCode();
        _viewModel.Code = MalformedCode;

        await _viewModel.Verify();

        Assert.True(_viewModel.IsCodeMalformed);
    }

    [Fact]
    public async Task UseAuthenticator_EmailCode_ReturnsToTheApp()
    {
        await _viewModel.SendEmailCode();

        _viewModel.UseAuthenticator();

        Assert.Equal(TwoFactorCodeSource.Authenticator, _viewModel.CodeSource);
    }

    [Fact]
    public async Task UseAuthenticator_EmailCode_ClearsTheCode()
    {
        await _viewModel.SendEmailCode();
        _viewModel.Code = ValidCode;

        _viewModel.UseAuthenticator();

        Assert.Empty(_viewModel.Code);
    }

    [Fact]
    public async Task UseAuthenticator_EmailCode_ClearsTheNotice()
    {
        await _viewModel.SendEmailCode();
        await _viewModel.SendEmailCode();

        _viewModel.UseAuthenticator();

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task UseAuthenticator_EndedVerification_KeepsTheEmail()
    {
        await _viewModel.SendEmailCode();
        _accounts.CompleteLogInWithEmailCode(default!, default!)
            .ThrowsForAnyArgs(CreateRejection(LoginCodeRejection.AttemptsExhausted, NoAttemptsLeft));
        _viewModel.Code = ValidCode;
        await _viewModel.Verify();

        _viewModel.UseAuthenticator();

        Assert.True(_viewModel.IsEmailCode);
    }

    [Fact]
    public void Cancel_PendingLogin_ReturnsToTheLoginWithTheIdentifier()
    {
        _viewModel.Cancel();

        _navigator.Received(1).ReturnToLogin(Nickname);
    }

    private void RestrictCompleteLogIn(AccountRestriction restriction, int lockMinutes)
    {
        var cause = new InvalidOperationException();
        var rejection = new AccountRestrictedException(restriction, lockMinutes, cause);
        _accounts.CompleteLogIn(default!, default!).ThrowsForAnyArgs(rejection);
    }

    private static LoginCodeRejectedException CreateRejection(LoginCodeRejection rejection, int remainingAttempts)
    {
        var cause = new InvalidOperationException();
        return new LoginCodeRejectedException(rejection, remainingAttempts, cause);
    }

    private void RecordWhileSending(CallInfo call)
    {
        _canVerifyWhileSending = _viewModel.CanVerify;
        _buttonTextKeyWhileSending = _viewModel.EmailCodeButtonTextKey;
    }

    private static AccountRestrictedException CreateLock()
    {
        var cause = new InvalidOperationException();
        return new AccountRestrictedException(AccountRestriction.Locked, LockMinutes, cause);
    }

    private void ThrowNotSent(EmailCodeNotSentReason reason)
    {
        var cause = new InvalidOperationException();
        var retryDelay = TimeSpan.FromSeconds(WaitSecondsWithFraction);
        var notSent = new EmailCodeNotSentException(reason, retryDelay, cause);
        _accounts.When(accounts => accounts.SendLoginEmailCode(Arg.Any<PendingVerification>())).Throw(notSent);
    }
}
