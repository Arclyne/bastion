using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.Login;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Screens;
using Bastion.Client.Screens.Login;
using Bastion.Client.Screens.MainMenu.Chat;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Accounts;
using NSubstitute;
using NSubstitute.Core;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bastion.Client.Tests.Screens.Login;

public sealed class TestLoginCodeViewModel : IDisposable
{
    private const string SpanishLanguageCode = "es-MX";
    private const string WholeTime = "5:00";
    private const string TimeAfterOneTick = "4:59";
    private const string NoTime = "0:00";
    private const int NoActiveTimers = 0;
    private const int AnswerWaitSeconds = 5;
    private const int CountdownTickSeconds = 1;
    private const int PartOfASecondMilliseconds = 400;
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
    private static readonly DateTimeOffset _openedAt = new(2026, 11, 27, 18, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan _countdownTick = TimeSpan.FromSeconds(CountdownTickSeconds);
    private static readonly TimeSpan _partOfASecond = TimeSpan.FromMilliseconds(PartOfASecondMilliseconds);
    private static readonly TimeSpan _answerWait = TimeSpan.FromSeconds(AnswerWaitSeconds);

    private readonly IAccountClient _accounts = Substitute.For<IAccountClient>();
    private readonly INavigator _navigator = Substitute.For<INavigator>();
    private readonly FakeLanguageService _languages = new();
    private readonly ManualTimeProvider _timeProvider = new(_openedAt);
    private readonly LoginCodeViewModel _viewModel;
    private bool _canVerifyWhileSending = true;
    private string _buttonTextKeyWhileSending = string.Empty;

    public TestLoginCodeViewModel()
    {
        var session = new LoggedInSession(SessionToken, Nickname, string.Empty);
        _accounts.CompleteLogIn(default!, default!).ReturnsForAnyArgs(session);
        _accounts.CompleteLogInWithEmailCode(default!, default!).ReturnsForAnyArgs(session);
        _viewModel = InlineUiContext.CreateViewModel(CreateViewModel);
    }

    public void Dispose()
    {
        _viewModel.Dispose();
    }

    [Fact]
    public void Constructor_PendingLogin_ShowsTheWholeTime()
    {
        string expectedText = FormatTimeLeft(WholeTime);

        Assert.Equal(expectedText, _viewModel.TimeLeftText);
    }

    [Fact]
    public void TimeLeftText_OneTickLater_ShowsLessTime()
    {
        string expectedText = FormatTimeLeft(TimeAfterOneTick);

        _timeProvider.Advance(_countdownTick);

        Assert.Equal(expectedText, _viewModel.TimeLeftText);
    }

    [Fact]
    public void TimeLeftText_PartOfASecondLater_RoundsUp()
    {
        string expectedText = FormatTimeLeft(WholeTime);

        _timeProvider.Advance(_partOfASecond);

        Assert.Equal(expectedText, _viewModel.TimeLeftText);
    }

    [Fact]
    public void TimeLeftText_TimeUp_ShowsZero()
    {
        string expectedText = FormatTimeLeft(NoTime);

        RunOutOfTime();

        Assert.Equal(expectedText, _viewModel.TimeLeftText);
    }

    [Fact]
    public void IsInProgress_AlmostTimeUp_StaysTrue()
    {
        _timeProvider.Advance(VerificationCodePolicy.TwoFactorValidity - _countdownTick);

        Assert.True(_viewModel.IsInProgress);
    }

    [Fact]
    public void IsInProgress_TimeUp_TurnsFalse()
    {
        RunOutOfTime();

        Assert.False(_viewModel.IsInProgress);
    }

    [Fact]
    public void IsInProgress_TickAfterTheTimeWasUp_TurnsFalse()
    {
        _timeProvider.Advance(VerificationCodePolicy.TwoFactorValidity + _partOfASecond);

        Assert.False(_viewModel.IsInProgress);
    }

    [Fact]
    public void NoticeMessage_TimeUp_AsksToLogInAgain()
    {
        RunOutOfTime();

        Assert.Equal(Strings.LoginCodeTimeUp, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task HasEnded_TimeUp_TellsTheServer()
    {
        var abandonment = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _accounts.When(accounts => accounts.AbandonLogIn(Arg.Any<PendingVerification>()))
            .Do(_ => abandonment.TrySetResult());

        RunOutOfTime();

        await abandonment.Task.WaitAsync(_answerWait, TestContext.Current.CancellationToken);
        _accounts.Received(1).AbandonLogIn(Arg.Any<PendingVerification>());
    }

    [Fact]
    public async Task Verify_TimeUpWhileWaiting_DoesNotEndTheVerification()
    {
        _accounts.When(accounts => accounts.CompleteLogIn(Arg.Any<PendingVerification>(), Arg.Any<string>()))
            .Do(_ => RunOutOfTime());
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.False(_viewModel.HasEnded);
    }

    [Fact]
    public async Task Verify_WrongCodeAfterTimeUp_SaysTheTimeIsUp()
    {
        _accounts.CompleteLogIn(default!, default!)
            .ThrowsForAnyArgs(CreateRejection(LoginCodeRejection.WrongCode, TwoAttemptsLeft));
        _accounts.When(accounts => accounts.CompleteLogIn(Arg.Any<PendingVerification>(), Arg.Any<string>()))
            .Do(_ => RunOutOfTime());
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.Equal(Strings.LoginCodeTimeUp, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Verify_ExpiredForTheServerInTheLastSecond_SaysTheTimeIsUp()
    {
        _accounts.CompleteLogIn(default!, default!).ThrowsForAnyArgs(CreateInvalidVerification());
        _timeProvider.Advance(VerificationCodePolicy.TwoFactorValidity - _countdownTick);
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.Equal(Strings.LoginCodeTimeUp, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task SendEmailCode_TimeUpWhileSending_SaysTheTimeIsUp()
    {
        _accounts.When(accounts => accounts.SendLoginEmailCode(Arg.Any<PendingVerification>()))
            .Do(_ => RunOutOfTime());

        await _viewModel.SendEmailCode();

        Assert.Equal(Strings.LoginCodeTimeUp, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Cancel_AfterTimeUp_TellsTheServerOnlyOnce()
    {
        var abandonment = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _accounts.When(accounts => accounts.AbandonLogIn(Arg.Any<PendingVerification>()))
            .Do(_ => abandonment.TrySetResult());
        RunOutOfTime();
        await abandonment.Task.WaitAsync(_answerWait, TestContext.Current.CancellationToken);

        _viewModel.Cancel();

        _accounts.Received(1).AbandonLogIn(Arg.Any<PendingVerification>());
    }

    [Fact]
    public async Task NoticeMessage_TimeUpAfterEnding_KeepsItsReason()
    {
        _accounts.CompleteLogIn(default!, default!)
            .ThrowsForAnyArgs(CreateRejection(LoginCodeRejection.AttemptsExhausted, NoAttemptsLeft));
        _viewModel.Code = ValidCode;
        await _viewModel.Verify();

        RunOutOfTime();

        Assert.Equal(Strings.LoginCodeAttemptsExhausted, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Verify_EndedVerification_StopsTheCountdown()
    {
        _accounts.CompleteLogIn(default!, default!)
            .ThrowsForAnyArgs(CreateRejection(LoginCodeRejection.AttemptsExhausted, NoAttemptsLeft));
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.Equal(NoActiveTimers, _timeProvider.CountActiveTimers());
    }

    [Fact]
    public void Dispose_PendingLogin_ReleasesTheTimer()
    {
        _viewModel.Dispose();

        Assert.False(_timeProvider.HasUndisposedTimers());
    }

    [Fact]
    public void Dispose_TimeUpWaitingForTheScreen_KeepsTheScreenAsItWas()
    {
        var uiContext = new QueuedUiContext();
        using LoginCodeViewModel viewModel = uiContext.CreateViewModel(CreateViewModel);
        RunOutOfTime();
        viewModel.Dispose();

        uiContext.RunQueued();

        Assert.True(viewModel.IsInProgress);
    }

    [Fact]
    public async Task Verify_AccountInOtherLanguage_ShowsTheGameInThatLanguage()
    {
        var spanishSession = new LoggedInSession(SessionToken, Nickname, SpanishLanguageCode);
        _accounts.CompleteLogIn(default!, default!).ReturnsForAnyArgs(spanishSession);
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.Equal(SpanishLanguageCode, _languages.CurrentLanguage.CultureName);
    }

    [Fact]
    public async Task Verify_AccountInOtherLanguage_DoesNotSaveItOnTheDevice()
    {
        var spanishSession = new LoggedInSession(SessionToken, Nickname, SpanishLanguageCode);
        _accounts.CompleteLogIn(default!, default!).ReturnsForAnyArgs(spanishSession);
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.False(_languages.HasSavedLanguage);
    }

    [Fact]
    public async Task Verify_EmptyCode_MarksCodeMissing()
    {
        _viewModel.Code = string.Empty;

        await _viewModel.Verify();

        Assert.True(_viewModel.IsCodeMissing);
    }

    [Fact]
    public async Task Verify_EmptyAfterAWrongCode_ClearsTheNotice()
    {
        _accounts.CompleteLogIn(default!, default!)
            .ThrowsForAnyArgs(CreateRejection(LoginCodeRejection.WrongCode, TwoAttemptsLeft));
        _viewModel.Code = ValidCode;
        await _viewModel.Verify();

        await _viewModel.Verify();

        Assert.Empty(_viewModel.NoticeMessage);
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
    public async Task Verify_SuspendedAccountWithEnd_SaysWhenItEnds()
    {
        string localEnd = ChatTimeText.FormatMoment(_expiresAt, _timeProvider);
        string expectedMessage = string.Format(CultureInfo.CurrentCulture, Strings.SanctionSuspendedUntilFormat, localEnd);
        (string, string) expectedNotice = (Strings.SanctionSuspendedTitle, expectedMessage);
        var cause = new InvalidOperationException();
        var rejection = new AccountRestrictedException(AccountRestriction.Suspended, NoLockMinutes, cause)
        {
            SuspendedUntil = _expiresAt,
        };
        _accounts.CompleteLogIn(default!, default!).ThrowsForAnyArgs(rejection);
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.Equal(expectedNotice, (_viewModel.NoticeTitle, _viewModel.NoticeMessage));
    }

    [Fact]
    public async Task Verify_BannedAccount_SaysTheBanIsPermanent()
    {
        (string, string) expectedNotice = (Strings.SanctionBannedTitle, Strings.SanctionBannedMessage);
        RestrictCompleteLogIn(AccountRestriction.Banned, NoLockMinutes);
        _viewModel.Code = ValidCode;

        await _viewModel.Verify();

        Assert.Equal(expectedNotice, (_viewModel.NoticeTitle, _viewModel.NoticeMessage));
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
    public async Task SendEmailCode_TooSoonAfterALostAnswer_SwitchesToTheEmail()
    {
        var lostAnswer = new ConnectionLostException(new InvalidOperationException());
        EmailCodeNotSentException tooSoon = CreateNotSent(EmailCodeNotSentReason.TooSoon);
        _accounts.When(accounts => accounts.SendLoginEmailCode(Arg.Any<PendingVerification>()))
            .Do(Callback.FirstThrow(lostAnswer).ThenThrow(tooSoon));
        await _viewModel.SendEmailCode();

        await _viewModel.SendEmailCode();

        Assert.True(_viewModel.IsEmailCode);
    }

    [Fact]
    public async Task SendEmailCode_TooSoonAfterAnUnreachableServer_StaysWithTheApp()
    {
        var unreachableServer = new ServerUnreachableException(new InvalidOperationException());
        EmailCodeNotSentException tooSoon = CreateNotSent(EmailCodeNotSentReason.TooSoon);
        _accounts.When(accounts => accounts.SendLoginEmailCode(Arg.Any<PendingVerification>()))
            .Do(Callback.FirstThrow(unreachableServer).ThenThrow(tooSoon));
        await _viewModel.SendEmailCode();

        await _viewModel.SendEmailCode();

        Assert.False(_viewModel.IsEmailCode);
    }

    [Fact]
    public async Task SendEmailCode_DeliveryFailedAfterUsingTheApp_ReturnsToTheEmail()
    {
        await _viewModel.SendEmailCode();
        _viewModel.UseAuthenticator();
        ThrowNotSent(EmailCodeNotSentReason.DeliveryFailed);

        await _viewModel.SendEmailCode();

        Assert.True(_viewModel.IsEmailCode);
    }

    [Fact]
    public async Task SendEmailCode_DeliveryFailedAfterASentCode_SaysTheEarlierCodeWorks()
    {
        await _viewModel.SendEmailCode();
        ThrowNotSent(EmailCodeNotSentReason.DeliveryFailed);

        await _viewModel.SendEmailCode();

        Assert.Equal(Strings.TwoFactorEmailCodeNotResent, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task SendEmailCode_DeliveryFailedAfterALostAnswer_AsksToTryAgain()
    {
        var lostAnswer = new ConnectionLostException(new InvalidOperationException());
        EmailCodeNotSentException notSent = CreateNotSent(EmailCodeNotSentReason.DeliveryFailed);
        _accounts.When(accounts => accounts.SendLoginEmailCode(Arg.Any<PendingVerification>()))
            .Do(Callback.FirstThrow(lostAnswer).ThenThrow(notSent));
        await _viewModel.SendEmailCode();

        await _viewModel.SendEmailCode();

        Assert.Equal(Strings.VerificationResendFailed, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task SendEmailCode_DeliveryFailedAfterALostResend_AsksToTryAgain()
    {
        var lostAnswer = new ConnectionLostException(new InvalidOperationException());
        EmailCodeNotSentException notSent = CreateNotSent(EmailCodeNotSentReason.DeliveryFailed);
        await _viewModel.SendEmailCode();
        _accounts.When(accounts => accounts.SendLoginEmailCode(Arg.Any<PendingVerification>()))
            .Do(Callback.FirstThrow(lostAnswer).ThenThrow(notSent));
        await _viewModel.SendEmailCode();

        await _viewModel.SendEmailCode();

        Assert.Equal(Strings.VerificationResendFailed, _viewModel.NoticeMessage);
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
    public async Task Code_TypedAfterAWrongOne_ClearsTheNotice()
    {
        LoginCodeRejectedException rejection = CreateRejection(LoginCodeRejection.WrongCode, TwoAttemptsLeft);
        _accounts.CompleteLogIn(default!, default!).ThrowsForAnyArgs(rejection);
        _viewModel.Code = ValidCode;
        await _viewModel.Verify();

        _viewModel.Code = ValidCode;

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task SendEmailCode_CodeMarkedAsMissing_RemovesTheMark()
    {
        await _viewModel.Verify();

        await _viewModel.SendEmailCode();

        Assert.False(_viewModel.HasCodeError);
    }

    [Fact]
    public async Task UseAuthenticator_EmailCodeMarkedAsMissing_RemovesTheMark()
    {
        await _viewModel.SendEmailCode();
        await _viewModel.Verify();

        _viewModel.UseAuthenticator();

        Assert.False(_viewModel.HasCodeError);
    }

    [Fact]
    public async Task HasCodeError_TimeUpWithTheCodeMissing_TurnsFalse()
    {
        await _viewModel.Verify();

        RunOutOfTime();

        Assert.False(_viewModel.HasCodeError);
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

    private static string FormatTimeLeft(string timeLeft)
    {
        return string.Format(CultureInfo.CurrentCulture, Strings.LoginCodeTimeLeftFormat, timeLeft);
    }

    private LoginCodeViewModel CreateViewModel()
    {
        var pendingVerification = new PendingVerification(VerificationToken, _expiresAt);
        var viewModel = new LoginCodeViewModel(
            pendingVerification,
            Nickname,
            _languages,
            _accounts,
            _navigator,
            _timeProvider);
        return viewModel;
    }

    private void RunOutOfTime()
    {
        _timeProvider.Advance(VerificationCodePolicy.TwoFactorValidity);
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

    private static InvalidVerificationException CreateInvalidVerification()
    {
        var cause = new InvalidOperationException();
        return new InvalidVerificationException(cause);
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
        EmailCodeNotSentException notSent = CreateNotSent(reason);
        _accounts.When(accounts => accounts.SendLoginEmailCode(Arg.Any<PendingVerification>())).Throw(notSent);
    }

    private static EmailCodeNotSentException CreateNotSent(EmailCodeNotSentReason reason)
    {
        var cause = new InvalidOperationException();
        var retryDelay = TimeSpan.FromSeconds(WaitSecondsWithFraction);
        return new EmailCodeNotSentException(reason, retryDelay, cause);
    }
}
