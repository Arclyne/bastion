using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Registrations;
using Bastion.Client.Screens;
using Bastion.Client.Screens.Registration;
using Bastion.Client.Tests.Fakes;
using NSubstitute;
using Xunit;

namespace Bastion.Client.Tests.Screens.Registration;

public sealed class TestEmailVerificationViewModel
{
    private const string PendingEmail = "marta@example.com";
    private const string PendingNickname = "marta_muros";
    private const string SixDigitCode = "482913";
    private const string PaddedCode = " 482913 ";
    private const string SpacedCode = "482 913";
    private const string FiveDigitCode = "48291";
    private const string CodeWithLetter = "48a913";
    private const int NoVerifications = 0;
    private const int OneRequest = 1;
    private const int TwoVerifications = 2;
    private const string HiddenPendingEmail = "ma***@example.com";
    private const int TwoResends = 2;
    private const string RoundedUpWait = "5:00";
    private const EmailVerificationRejection RejectionMissingFromEnum = (EmailVerificationRejection)99;

    private static readonly TimeSpan _fractionalRetryDelay = TimeSpan.FromSeconds(299.2);

    private readonly FakeRegistrationClient _registrations = new();
    private readonly INavigator _navigator = Substitute.For<INavigator>();

    [Theory]
    [InlineData("marta@example.com", "ma***@example.com")]
    [InlineData("a.villalobos@ejemplo.mx", "a.***@ejemplo.mx")]
    [InlineData("abc@example.com", "ab***@example.com")]
    [InlineData("ab@example.com", "a***@example.com")]
    [InlineData("m@example.com", "***@example.com")]
    public void Constructor_CodeSent_IntroHidesLocalPart(string email, string hiddenEmail)
    {
        var pendingAccount = new PendingAccount(email, VerificationCodeDelivery.Sent);
        string expectedIntro = FormatWithCurrentCulture(Strings.VerificationSentFormat, hiddenEmail);

        var viewModel = new EmailVerificationViewModel(pendingAccount, _registrations, _navigator);

        Assert.Equal(expectedIntro, viewModel.IntroMessage);
    }

    [Fact]
    public void Constructor_ReturningWithNickname_IntroNamesNicknameEmail()
    {
        PendingAccount pendingAccount = CreateReturningAccount(PendingNickname);
        string expectedIntro = FormatWithCurrentCulture(Strings.VerificationPendingNicknameFormat, PendingNickname);

        var viewModel = new EmailVerificationViewModel(pendingAccount, _registrations, _navigator);

        Assert.Equal(expectedIntro, viewModel.IntroMessage);
    }

    [Fact]
    public void Constructor_ReturningWithEmail_IntroHidesLocalPart()
    {
        PendingAccount pendingAccount = CreateReturningAccount(PendingEmail);
        string expectedIntro = FormatWithCurrentCulture(Strings.VerificationPendingEmailFormat, HiddenPendingEmail);

        var viewModel = new EmailVerificationViewModel(pendingAccount, _registrations, _navigator);

        Assert.Equal(expectedIntro, viewModel.IntroMessage);
    }

    [Fact]
    public void Constructor_CodeNotSent_IntroAsksForAnotherCode()
    {
        var pendingAccount = new PendingAccount(PendingEmail, VerificationCodeDelivery.NotSent);

        var viewModel = new EmailVerificationViewModel(pendingAccount, _registrations, _navigator);

        Assert.Equal(Strings.VerificationNotSent, viewModel.IntroMessage);
    }

    [Theory]
    [InlineData(FiveDigitCode)]
    [InlineData(CodeWithLetter)]
    public async Task Verify_MalformedCode_MarksCodeMalformed(string code)
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        viewModel.Code = code;

        await viewModel.Verify();

        Assert.True(viewModel.IsCodeMalformed);
    }

    [Fact]
    public async Task Verify_MalformedCode_DoesNotContactServer()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        viewModel.Code = FiveDigitCode;

        await viewModel.Verify();

        Assert.Equal(NoVerifications, _registrations.VerifyEmailCount);
    }

    [Fact]
    public async Task Code_ChangedAfterMalformedCode_ClearsMalformedMark()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        viewModel.Code = FiveDigitCode;
        await viewModel.Verify();

        viewModel.Code = SixDigitCode;

        Assert.False(viewModel.IsCodeMalformed);
    }

    [Theory]
    [InlineData(PaddedCode)]
    [InlineData(SpacedCode)]
    public async Task Verify_CodeWithSpaces_SendsOnlyDigits(string typedCode)
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        viewModel.Code = typedCode;

        await viewModel.Verify();

        Assert.Equal(SixDigitCode, _registrations.LastEnteredCode);
    }

    [Fact]
    public async Task Verify_WellFormedCode_SendsUnmaskedIdentifier()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        viewModel.Code = SixDigitCode;

        await viewModel.Verify();

        Assert.Equal(PendingEmail, _registrations.LastVerificationIdentifier);
    }

    [Fact]
    public async Task Verify_AcceptedCode_ShowsLoginForPendingIdentifier()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        viewModel.Code = SixDigitCode;

        await viewModel.Verify();

        _navigator.Received(1).ShowLoginAfterVerification(PendingEmail);
    }

    [Fact]
    public async Task Verify_InvalidCode_ShowsCodeRejected()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        RejectVerification(EmailVerificationRejection.Invalid);
        viewModel.Code = SixDigitCode;
        (NoticeTone, string) expectedNotice = (NoticeTone.Warning, Strings.VerificationCodeRejected);

        await viewModel.Verify();

        Assert.Equal(expectedNotice, (viewModel.NoticeTone, viewModel.NoticeMessage));
    }

    [Fact]
    public async Task Verify_ExpiredCode_ShowsCodeExpired()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        RejectVerification(EmailVerificationRejection.Expired);
        viewModel.Code = SixDigitCode;
        (NoticeTone, string) expectedNotice = (NoticeTone.Warning, Strings.VerificationCodeExpired);

        await viewModel.Verify();

        Assert.Equal(expectedNotice, (viewModel.NoticeTone, viewModel.NoticeMessage));
    }

    [Fact]
    public async Task Verify_RejectionMissingFromEnum_ThrowsArgumentOutOfRangeException()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        RejectVerification(RejectionMissingFromEnum);
        viewModel.Code = SixDigitCode;
        Func<Task> verify = viewModel.Verify;

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(verify);
    }

    [Fact]
    public async Task Verify_RejectedCode_StaysOnVerification()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        RejectVerification(EmailVerificationRejection.Invalid);
        viewModel.Code = SixDigitCode;
        await viewModel.Verify();

        Assert.Empty(_navigator.ReceivedCalls());
    }

    [Fact]
    public async Task Verify_ServerUnreachable_OpensRetryDialog()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        _registrations.VerificationFailure = new ServerUnreachableException();
        viewModel.Code = SixDigitCode;
        (bool, string, string, bool) expectedDialog = (
            true,
            nameof(Strings.DialogServerUnreachableTitle),
            nameof(Strings.DialogServerUnreachableMessage),
            true);

        await viewModel.Verify();

        Assert.Equal(expectedDialog, ReadDialog(viewModel));
    }

    [Fact]
    public async Task Verify_ConnectionLost_OpensOutcomeUnknownDialog()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        _registrations.VerificationFailure = new ConnectionLostException();
        viewModel.Code = SixDigitCode;
        (bool, string, string, bool) expectedDialog = (
            true,
            nameof(Strings.DialogConnectionLostTitle),
            nameof(Strings.VerificationOutcomeUnknown),
            false);

        await viewModel.Verify();

        Assert.Equal(expectedDialog, ReadDialog(viewModel));
    }

    [Fact]
    public async Task Verify_ServerError_OpensServerErrorDialog()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        _registrations.VerificationFailure = new ServerErrorException();
        viewModel.Code = SixDigitCode;
        (bool, string, string, bool) expectedDialog = (
            true,
            nameof(Strings.DialogServerErrorTitle),
            nameof(Strings.VerificationServerError),
            false);

        await viewModel.Verify();

        Assert.Equal(expectedDialog, ReadDialog(viewModel));
    }

    [Fact]
    public async Task Verify_FailedVerification_LeavesScreenIdle()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        _registrations.VerificationFailure = new ServerErrorException();
        viewModel.Code = SixDigitCode;

        await viewModel.Verify();

        Assert.True(viewModel.IsIdle);
    }

    [Fact]
    public async Task RetryRequest_AfterUnreachableVerification_SendsCodeAgain()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        _registrations.VerificationFailure = new ServerUnreachableException();
        viewModel.Code = SixDigitCode;
        await viewModel.Verify();

        await viewModel.RetryRequest();

        Assert.Equal(TwoVerifications, _registrations.VerifyEmailCount);
    }

    [Fact]
    public async Task RetryRequest_AfterUnreachableResend_AsksForCodeAgain()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        _registrations.ResendFailure = new ServerUnreachableException();
        await viewModel.ResendCode();

        await viewModel.RetryRequest();

        Assert.Equal(TwoResends, _registrations.ResendVerificationCodeCount);
    }

    [Fact]
    public async Task CloseDialog_OpenDialog_ClosesDialog()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        _registrations.VerificationFailure = new ServerErrorException();
        viewModel.Code = SixDigitCode;
        await viewModel.Verify();

        viewModel.CloseDialog();

        Assert.False(viewModel.IsDialogOpen);
    }

    [Fact]
    public async Task ResendCode_AnyAnswer_SendsPendingIdentifier()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();

        await viewModel.ResendCode();

        Assert.Equal(PendingEmail, _registrations.LastResentIdentifier);
    }

    [Fact]
    public async Task ResendCode_CodeSent_ShowsCodeResent()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        _registrations.ResendDelivery = VerificationCodeDelivery.Sent;
        (NoticeTone, string) expectedNotice = (NoticeTone.Success, Strings.RegistrationCodeResent);

        await viewModel.ResendCode();

        Assert.Equal(expectedNotice, (viewModel.NoticeTone, viewModel.NoticeMessage));
    }

    [Fact]
    public async Task ResendCode_FirstEmailNotSent_IntroNamesTheEmail()
    {
        var pendingAccount = new PendingAccount(PendingEmail, VerificationCodeDelivery.NotSent);
        var viewModel = new EmailVerificationViewModel(pendingAccount, _registrations, _navigator);
        _registrations.ResendDelivery = VerificationCodeDelivery.Sent;
        string expectedIntro = FormatWithCurrentCulture(Strings.VerificationSentFormat, HiddenPendingEmail);

        await viewModel.ResendCode();

        Assert.Equal(expectedIntro, viewModel.IntroMessage);
    }

    [Fact]
    public async Task ResendCode_CodeMarkedMalformed_ClearsMark()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        viewModel.Code = FiveDigitCode;
        await viewModel.Verify();

        await viewModel.ResendCode();

        Assert.False(viewModel.IsCodeMalformed);
    }

    [Fact]
    public async Task ResendCode_CodeNotSent_ShowsResendFailed()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        _registrations.ResendDelivery = VerificationCodeDelivery.NotSent;
        (NoticeTone, string) expectedNotice = (NoticeTone.Warning, Strings.VerificationResendFailed);

        await viewModel.ResendCode();

        Assert.Equal(expectedNotice, (viewModel.NoticeTone, viewModel.NoticeMessage));
    }

    [Fact]
    public async Task ResendCode_Throttled_ShowsRoundedUpWait()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        var cause = new InvalidOperationException();
        _registrations.ResendFailure = new EmailVerificationResendThrottledException(_fractionalRetryDelay, cause);
        string expectedMessage = FormatWithCurrentCulture(Strings.RegistrationResendWaitFormat, RoundedUpWait);

        await viewModel.ResendCode();

        Assert.Equal(expectedMessage, viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ResendCode_NoPendingAccount_ShowsAccountNotPending()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        var cause = new InvalidOperationException();
        _registrations.ResendFailure = new EmailVerificationRejectedException(
            EmailVerificationRejection.Invalid,
            cause);
        (NoticeTone, string) expectedNotice = (NoticeTone.Warning, Strings.VerificationAccountNotPending);

        await viewModel.ResendCode();

        Assert.Equal(expectedNotice, (viewModel.NoticeTone, viewModel.NoticeMessage));
    }

    [Fact]
    public async Task ResendCode_ServerUnreachable_OpensRetryDialog()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        _registrations.ResendFailure = new ServerUnreachableException();
        (bool, string, string, bool) expectedDialog = (
            true,
            nameof(Strings.DialogServerUnreachableTitle),
            nameof(Strings.DialogServerUnreachableMessage),
            true);

        await viewModel.ResendCode();

        Assert.Equal(expectedDialog, ReadDialog(viewModel));
    }

    [Fact]
    public async Task ResendCode_ConnectionLost_OpensConnectionLostDialog()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        _registrations.ResendFailure = new ConnectionLostException();
        (bool, string, string, bool) expectedDialog = (
            true,
            nameof(Strings.DialogConnectionLostTitle),
            nameof(Strings.DialogConnectionLostMessage),
            false);

        await viewModel.ResendCode();

        Assert.Equal(expectedDialog, ReadDialog(viewModel));
    }

    [Fact]
    public async Task ResendCode_ServerError_OpensResendFailedDialog()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        _registrations.ResendFailure = new ServerErrorException();
        (bool, string, string, bool) expectedDialog = (
            true,
            nameof(Strings.DialogServerErrorTitle),
            nameof(Strings.VerificationResendFailed),
            false);

        await viewModel.ResendCode();

        Assert.Equal(expectedDialog, ReadDialog(viewModel));
    }

    [Fact]
    public void VerifyLater_AnyState_ReturnsToLoginWithIdentifier()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();

        viewModel.VerifyLater();

        _navigator.Received(1).ReturnToLogin(PendingEmail);
    }

    [Fact]
    public async Task CloseDialog_ConnectionLostWhileVerifying_ReturnsToLoginWithIdentifier()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        viewModel.Code = SixDigitCode;
        _registrations.VerificationFailure = new ConnectionLostException();
        await viewModel.Verify();

        viewModel.CloseDialog();

        _navigator.Received(1).ReturnToLogin(PendingEmail);
    }

    [Fact]
    public async Task CloseDialog_ServerUnreachableWhileVerifying_StaysOnVerification()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        viewModel.Code = SixDigitCode;
        _registrations.VerificationFailure = new ServerUnreachableException();
        await viewModel.Verify();

        viewModel.CloseDialog();

        _navigator.DidNotReceive().ReturnToLogin(PendingEmail);
    }

    [Fact]
    public async Task IsIdle_WhileVerifying_ReturnsFalse()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        viewModel.Code = SixDigitCode;
        _registrations.HoldsRequests = true;
        Task request = viewModel.Verify();
        await _registrations.RequestStarted.Task;

        bool isIdle = viewModel.IsIdle;
        _registrations.RequestRelease.SetResult();
        await request;

        Assert.False(isIdle);
    }

    [Fact]
    public async Task IsIdle_WhileResending_ReturnsFalse()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        viewModel.Code = SixDigitCode;
        _registrations.HoldsRequests = true;
        Task request = viewModel.ResendCode();
        await _registrations.RequestStarted.Task;

        bool isIdle = viewModel.IsIdle;
        _registrations.RequestRelease.SetResult();
        await request;

        Assert.False(isIdle);
    }

    [Fact]
    public async Task Verify_WhileVerifying_DoesNotSendAgain()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        viewModel.Code = SixDigitCode;
        _registrations.HoldsRequests = true;
        Task request = viewModel.Verify();
        await _registrations.RequestStarted.Task;

        Task repeatedRequest = viewModel.Verify();
        _registrations.RequestRelease.SetResult();
        await request;
        await repeatedRequest;

        Assert.Equal(OneRequest, _registrations.VerifyEmailCount);
    }

    [Fact]
    public async Task ResendCode_WhileResending_DoesNotSendAgain()
    {
        EmailVerificationViewModel viewModel = CreateViewModelForEmail();
        viewModel.Code = SixDigitCode;
        _registrations.HoldsRequests = true;
        Task request = viewModel.ResendCode();
        await _registrations.RequestStarted.Task;

        Task repeatedRequest = viewModel.ResendCode();
        _registrations.RequestRelease.SetResult();
        await request;
        await repeatedRequest;

        Assert.Equal(OneRequest, _registrations.ResendVerificationCodeCount);
    }

    private static string FormatWithCurrentCulture(string format, object argument)
    {
        return string.Format(CultureInfo.CurrentCulture, format, argument);
    }

    private static PendingAccount CreateReturningAccount(string identifier)
    {
        var pendingAccount = new PendingAccount(identifier, VerificationCodeDelivery.Sent)
        {
            IsReturning = true,
        };
        return pendingAccount;
    }

    private EmailVerificationViewModel CreateViewModelForEmail()
    {
        var pendingAccount = new PendingAccount(PendingEmail, VerificationCodeDelivery.Sent);
        return new EmailVerificationViewModel(pendingAccount, _registrations, _navigator);
    }

    private void RejectVerification(EmailVerificationRejection rejection)
    {
        var cause = new InvalidOperationException();
        _registrations.VerificationFailure = new EmailVerificationRejectedException(rejection, cause);
    }

    private static (bool, string, string, bool) ReadDialog(EmailVerificationViewModel viewModel)
    {
        (bool, string, string, bool) dialog = (
            viewModel.IsDialogOpen,
            viewModel.DialogTitleKey,
            viewModel.DialogMessageKey,
            viewModel.CanRetry);
        return dialog;
    }
}
