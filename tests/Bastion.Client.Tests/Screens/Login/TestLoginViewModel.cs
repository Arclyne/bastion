using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.Login;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Registrations;
using Bastion.Client.Networking.Reports;
using Bastion.Client.Screens;
using Bastion.Client.Screens.Login;
using Bastion.Client.Screens.MainMenu.Chat;
using Bastion.Client.Screens.Registration;
using Bastion.Client.Tests.Fakes;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NSubstitute.Extensions;
using Xunit;

namespace Bastion.Client.Tests.Screens.Login;

public sealed class TestLoginViewModel
{
    private const string AnyPassword = "any-password";
    private const string MinimumVersion = "0.2.0";
    private const string MalformedIdentifier = "marta@";
    private const string WellFormedNickname = "marta_muros";
    private const string WellFormedEmail = "marta@example.com";
    private const string PaddedNickname = " marta_muros ";
    private const string VerificationToken = "verification-token";
    private const int NoLockMinutes = 0;
    private const int OneLockMinute = 1;
    private const int NoServerCalls = 0;
    private const int TwoServerCalls = 2;
    private const int GuestRetryAfterMinutes = 12;
    private const string SpanishLanguageCode = "es-MX";
    private const string SessionToken = "session-token";
    private const string GuestNickname = "Guest#3";

    private static readonly DateTime _expiresAt = new(2026, 11, 27, 18, 5, 0, DateTimeKind.Utc);

    private readonly FakeLanguageService _languages = new();
    private readonly IAccountClient _accounts = Substitute.For<IAccountClient>();
    private readonly INavigator _navigator = Substitute.For<INavigator>();
    private readonly LoginViewModel _viewModel;

    public TestLoginViewModel()
    {
        _accounts.LogIn(default!)
            .ReturnsForAnyArgs(new LoggedInSession(SessionToken, WellFormedNickname, string.Empty));
        _accounts.EnterAsGuest().Returns(CreateGuestSession(SpanishLanguageCode));
        _viewModel = new LoginViewModel(_languages, _accounts, _navigator, TimeProvider.System)
        {
            Password = AnyPassword,
        };
    }

    [Fact]
    public async Task LogIn_TwoFactorAccount_ShowsTheCodeScreen()
    {
        var pendingVerification = new PendingVerification(VerificationToken, _expiresAt);
        var cause = new InvalidOperationException();
        _accounts.LogIn(default!).ThrowsForAnyArgs(new TwoFactorRequiredException(pendingVerification, cause));
        _viewModel.Identifier = WellFormedNickname;

        await _viewModel.LogIn();

        _navigator.Received(1).ShowLoginCode(
            Arg.Is<PendingVerification>(verification => verification.VerificationToken == VerificationToken),
            WellFormedNickname);
    }

    [Theory]
    [InlineData(AccountRestriction.Locked)]
    [InlineData(AccountRestriction.TooManyAttempts)]
    [InlineData(AccountRestriction.Suspended)]
    [InlineData(AccountRestriction.Banned)]
    public async Task LogIn_RestrictedAccount_ClearsThePassword(AccountRestriction restriction)
    {
        _viewModel.Identifier = WellFormedNickname;
        RestrictLogIn(restriction);

        await _viewModel.LogIn();

        Assert.Equal(string.Empty, _viewModel.Password);
    }

    [Fact]
    public async Task LogIn_FailureDialogOpen_SendsNothingElse()
    {
        await OpenFailureDialog();

        await _viewModel.LogIn();

        _accounts.ReceivedWithAnyArgs(1).LogIn(default!);
    }

    [Fact]
    public async Task LogIn_GuestNoticeOpen_SendsNothing()
    {
        _viewModel.Identifier = WellFormedNickname;
        _viewModel.AskToEnterAsGuest();

        await _viewModel.LogIn();

        _accounts.DidNotReceiveWithAnyArgs().LogIn(default!);
    }

    [Fact]
    public async Task RetryLogIn_FailureDialogOpen_SendsTheCredentialsAgain()
    {
        await OpenFailureDialog();

        await _viewModel.RetryLogIn();

        _accounts.ReceivedWithAnyArgs(TwoServerCalls).LogIn(default!);
    }

    [Fact]
    public async Task CloseOpenDialog_FailureDialogOpen_ClosesIt()
    {
        await OpenFailureDialog();

        _viewModel.CloseOpenDialog();

        Assert.False(_viewModel.IsDialogOpen);
    }

    [Fact]
    public void CloseOpenDialog_GuestNoticeOpen_ClosesIt()
    {
        _viewModel.AskToEnterAsGuest();

        _viewModel.CloseOpenDialog();

        Assert.False(_viewModel.IsGuestNoticeOpen);
    }

    [Fact]
    public void OpenRegistration_AnyState_ShowsRegistration()
    {
        _viewModel.OpenRegistration();

        _navigator.Received(1).ShowRegistration();
    }

    [Fact]
    public void ExitGame_AnyState_ClosesTheGame()
    {
        _viewModel.ExitGame();

        _navigator.Received(1).ExitGame();
    }

    [Fact]
    public async Task LogIn_WrongCredentials_SaysTheyDoNotMatch()
    {
        (NoticeTone, string) expectedNotice = (NoticeTone.Error, Strings.LoginCredentialsRejected);
        RejectCredentials();

        await _viewModel.LogIn();

        Assert.Equal(expectedNotice, (_viewModel.NoticeTone, _viewModel.NoticeMessage));
    }

    [Fact]
    public async Task LogIn_WrongCredentials_ClearsThePassword()
    {
        RejectCredentials();

        await _viewModel.LogIn();

        Assert.Empty(_viewModel.Password);
    }

    [Fact]
    public async Task LogIn_EmptyPassword_MarksPasswordMissing()
    {
        _viewModel.Identifier = WellFormedNickname;
        _viewModel.Password = string.Empty;

        await _viewModel.LogIn();

        Assert.True(_viewModel.IsPasswordMissing);
    }

    [Fact]
    public async Task LogIn_ServerError_ShowsTheServerErrorDialog()
    {
        (bool, string) expectedDialog = (true, nameof(Strings.DialogServerErrorTitle));
        var cause = new InvalidOperationException();
        _accounts.LogIn(default!).ThrowsForAnyArgs(new ServerErrorException(cause));
        _viewModel.Identifier = WellFormedNickname;

        await _viewModel.LogIn();

        Assert.Equal(expectedDialog, (_viewModel.IsDialogOpen, _viewModel.DialogTitleKey));
    }

    [Fact]
    public async Task LogIn_PendingAccount_ShowsVerificationForTrimmedIdentifier()
    {
        _viewModel.Identifier = PaddedNickname;
        RestrictLogIn(AccountRestriction.Pending);

        await _viewModel.LogIn();

        _navigator.Received(1).ShowEmailVerification(
            Arg.Is<PendingAccount>(account => account.Identifier == WellFormedNickname));
    }

    [Fact]
    public async Task LogIn_PendingAccount_ShowsCodeAsSent()
    {
        _viewModel.Identifier = WellFormedEmail;
        RestrictLogIn(AccountRestriction.Pending);

        await _viewModel.LogIn();

        _navigator.Received(1).ShowEmailVerification(
            Arg.Is<PendingAccount>(account => account.VerificationCodeDelivery == VerificationCodeDelivery.Sent));
    }

    [Fact]
    public async Task LogIn_PendingAccount_ShowsThatTheCodeIsNotNew()
    {
        _viewModel.Identifier = WellFormedNickname;
        RestrictLogIn(AccountRestriction.Pending);

        await _viewModel.LogIn();

        _navigator.Received(1).ShowEmailVerification(Arg.Is<PendingAccount>(account => account.IsReturning));
    }

    [Fact]
    public async Task LogIn_AccountInOtherLanguage_ShowsTheGameInThatLanguage()
    {
        _accounts.LogIn(default!).ReturnsForAnyArgs(CreateSpanishSession());
        _viewModel.Identifier = WellFormedNickname;

        await _viewModel.LogIn();

        Assert.Equal(SpanishLanguageCode, _languages.CurrentLanguage.CultureName);
    }

    [Fact]
    public async Task LogIn_AccountInOtherLanguage_DoesNotSaveItOnTheDevice()
    {
        _accounts.LogIn(default!).ReturnsForAnyArgs(CreateSpanishSession());
        _viewModel.Identifier = WellFormedNickname;

        await _viewModel.LogIn();

        Assert.False(_languages.HasSavedLanguage);
    }

    [Fact]
    public async Task LogIn_LockWithOneMinuteLeft_SaysItInSingular()
    {
        var cause = new InvalidOperationException();
        _accounts.LogIn(default!)
            .ThrowsForAnyArgs(new AccountRestrictedException(AccountRestriction.Locked, OneLockMinute, cause));
        _viewModel.Identifier = WellFormedNickname;

        await _viewModel.LogIn();

        Assert.Equal(Strings.LoginAccountLockedOneMinuteTitle, _viewModel.NoticeTitle);
    }

    [Fact]
    public async Task LogIn_LockJustStarted_SaysTooManyAttempts()
    {
        _viewModel.Identifier = WellFormedNickname;
        RestrictLogIn(AccountRestriction.TooManyAttempts);

        await _viewModel.LogIn();

        Assert.Equal(Strings.LoginTooManyAttemptsTitle, _viewModel.NoticeTitle);
    }

    [Fact]
    public async Task LogIn_BannedAccount_SaysTheBanIsPermanent()
    {
        (string, string) expectedNotice = (Strings.SanctionBannedTitle, Strings.SanctionBannedMessage);
        _viewModel.Identifier = WellFormedNickname;
        RestrictLogIn(AccountRestriction.Banned);

        await _viewModel.LogIn();

        Assert.Equal(expectedNotice, (_viewModel.NoticeTitle, _viewModel.NoticeMessage));
    }

    [Fact]
    public async Task LogIn_SuspendedAccount_SaysItIsSuspended()
    {
        _viewModel.Identifier = WellFormedNickname;
        RestrictLogIn(AccountRestriction.Suspended);

        await _viewModel.LogIn();

        Assert.Equal(Strings.LoginAccountSanctioned, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task LogIn_SuspendedAccountWithEnd_SaysWhenItEnds()
    {
        string localEnd = ChatTimeText.FormatMoment(_expiresAt, TimeProvider.System);
        string expectedMessage = string.Format(CultureInfo.CurrentCulture, Strings.SanctionSuspendedUntilFormat, localEnd);
        var cause = new InvalidOperationException();
        var rejection = new AccountRestrictedException(AccountRestriction.Suspended, NoLockMinutes, cause)
        {
            SuspendedUntil = _expiresAt,
        };
        _accounts.LogIn(default!).ThrowsForAnyArgs(rejection);
        _viewModel.Identifier = WellFormedNickname;

        await _viewModel.LogIn();

        Assert.Equal(expectedMessage, _viewModel.NoticeMessage);
    }

    [Fact]
    public void ShowAccountVerified_AnyIdentifier_FillsIdentifier()
    {
        _viewModel.ShowAccountVerified(WellFormedEmail);

        Assert.Equal(WellFormedEmail, _viewModel.Identifier);
    }

    [Fact]
    public void ShowAccountVerified_AnyIdentifier_ShowsAccountVerified()
    {
        (NoticeTone, string) expectedNotice = (NoticeTone.Success, Strings.LoginAccountVerified);

        _viewModel.ShowAccountVerified(WellFormedEmail);

        Assert.Equal(expectedNotice, (_viewModel.NoticeTone, _viewModel.NoticeMessage));
    }

    [Fact]
    public void ShowSessionEnded_RegisteredPlayer_AsksToSignInAgain()
    {
        _viewModel.ShowSessionEnded(CreateSpanishSession());

        Assert.Equal(Strings.LoginSessionEnded, _viewModel.NoticeMessage);
    }

    [Fact]
    public void ShowSessionEnded_Guest_OffersToEnterAgainOrCreateAnAccount()
    {
        _viewModel.ShowSessionEnded(CreateGuestSession(SpanishLanguageCode));

        Assert.Equal(Strings.LoginGuestSessionEnded, _viewModel.NoticeMessage);
    }

    [Fact]
    public void ShowSessionEnded_NullSession_ThrowsArgumentNullException()
    {
        Action showSessionEnded = () => _viewModel.ShowSessionEnded(null!);

        Assert.Throws<ArgumentNullException>("endedSession", showSessionEnded);
    }

    [Fact]
    public void ShowTooManyAttempts_Always_ShowsTheLockNotice()
    {
        _viewModel.ShowTooManyAttempts();

        Assert.Equal(Strings.LoginTooManyAttemptsMessage, _viewModel.NoticeMessage);
    }

    [Fact]
    public void ShowSanction_Suspension_ShowsSuspensionTitle()
    {
        var sanction = new SanctionAppliedEventArgs(SanctionReach.Account, _expiresAt);

        _viewModel.ShowSanction(CreateSpanishSession(), sanction, TimeProvider.System);

        Assert.Equal(Strings.SanctionSuspendedTitle, _viewModel.NoticeTitle);
    }

    [Fact]
    public void ShowSanction_SuspendedGuest_SaysTheGuestAccountIsBlocked()
    {
        (string, string) expectedNotice = (Strings.SanctionGuestTitle, Strings.SanctionGuestMessage);
        var sanction = new SanctionAppliedEventArgs(SanctionReach.Account, _expiresAt);

        _viewModel.ShowSanction(CreateGuestSession(SpanishLanguageCode), sanction, TimeProvider.System);

        Assert.Equal(expectedNotice, (_viewModel.NoticeTitle, _viewModel.NoticeMessage));
    }

    [Fact]
    public void ShowSanction_BannedGuest_SaysTheGuestAccountIsBlocked()
    {
        (string, string) expectedNotice = (Strings.SanctionGuestTitle, Strings.SanctionGuestMessage);
        var sanction = new SanctionAppliedEventArgs(SanctionReach.Account, endsAt: null);

        _viewModel.ShowSanction(CreateGuestSession(SpanishLanguageCode), sanction, TimeProvider.System);

        Assert.Equal(expectedNotice, (_viewModel.NoticeTitle, _viewModel.NoticeMessage));
    }

    [Fact]
    public void ShowSanction_NullSession_ThrowsArgumentNullException()
    {
        var sanction = new SanctionAppliedEventArgs(SanctionReach.Account, endsAt: null);
        Action showSanction = () => _viewModel.ShowSanction(null!, sanction, TimeProvider.System);

        Assert.Throws<ArgumentNullException>("endedSession", showSanction);
    }

    [Fact]
    public void ShowSanction_Suspension_ShowsWhenItEnds()
    {
        string localEnd = ChatTimeText.FormatMoment(_expiresAt, TimeProvider.System);
        string expectedMessage = string.Format(CultureInfo.CurrentCulture, Strings.SanctionSuspendedUntilFormat, localEnd);
        var sanction = new SanctionAppliedEventArgs(SanctionReach.Account, _expiresAt);

        _viewModel.ShowSanction(CreateSpanishSession(), sanction, TimeProvider.System);

        Assert.Equal(expectedMessage, _viewModel.NoticeMessage);
    }

    [Fact]
    public void ShowSanction_Ban_ShowsBanNotice()
    {
        (NoticeTone, string) expectedNotice = (NoticeTone.Error, Strings.SanctionBannedMessage);
        var sanction = new SanctionAppliedEventArgs(SanctionReach.Account, endsAt: null);

        _viewModel.ShowSanction(CreateSpanishSession(), sanction, TimeProvider.System);

        Assert.Equal(expectedNotice, (_viewModel.NoticeTone, _viewModel.NoticeMessage));
    }

    [Fact]
    public async Task LogIn_MalformedIdentifier_MarksIdentifierMalformed()
    {
        _viewModel.Identifier = MalformedIdentifier;

        await _viewModel.LogIn();

        Assert.True(_viewModel.IsIdentifierMalformed);
    }

    [Fact]
    public async Task LogIn_MalformedIdentifier_DoesNotContactServer()
    {
        _viewModel.Identifier = MalformedIdentifier;

        await _viewModel.LogIn();

        _accounts.DidNotReceiveWithAnyArgs().LogIn(default!);
    }

    [Fact]
    public async Task LogIn_EmptyIdentifier_DoesNotMarkIdentifierMalformed()
    {
        _viewModel.Identifier = string.Empty;

        await _viewModel.LogIn();

        Assert.False(_viewModel.IsIdentifierMalformed);
    }

    [Theory]
    [InlineData(WellFormedNickname)]
    [InlineData(WellFormedEmail)]
    [InlineData(PaddedNickname)]
    [InlineData("peón_ñandú")]
    [InlineData("josé.peña@correo.mx")]
    public async Task LogIn_WellFormedIdentifier_ContactsServer(string identifier)
    {
        _viewModel.Identifier = identifier;

        await _viewModel.LogIn();

        _accounts.ReceivedWithAnyArgs(1).LogIn(default!);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public async Task LogIn_EnglishOrSpanishIdentifier_SendsSameIdentifier(string identifier)
    {
        _viewModel.Identifier = identifier;

        await _viewModel.LogIn();

        _accounts.Received(1).LogIn(Arg.Is<LoginCredentials>(credentials => credentials.Identifier == identifier));
    }

    [Fact]
    public async Task Identifier_ChangedAfterMalformed_ClearsMalformedMark()
    {
        _viewModel.Identifier = MalformedIdentifier;
        await _viewModel.LogIn();

        _viewModel.Identifier = WellFormedNickname;

        Assert.False(_viewModel.IsIdentifierMalformed);
    }

    [Fact]
    public async Task ConfirmGuestEntry_AcceptedEntry_ShowsTheMainMenuAsGuest()
    {
        _viewModel.AskToEnterAsGuest();

        await _viewModel.ConfirmGuestEntry();

        _navigator.Received(1).ShowMainMenu(Arg.Is<LoggedInSession>(session => session.IsGuest));
    }

    [Fact]
    public async Task ConfirmGuestEntry_GuestWithPreferredLanguage_KeepsTheClientLanguage()
    {
        _accounts.EnterAsGuest().Returns(CreateGuestSession(SpanishLanguageCode));
        SupportedLanguage languageBeforeEntry = _languages.CurrentLanguage;
        _viewModel.AskToEnterAsGuest();

        await _viewModel.ConfirmGuestEntry();

        Assert.Equal(languageBeforeEntry, _languages.CurrentLanguage);
    }

    [Fact]
    public void CloseOpenDialog_OpenGuestNotice_ClosesTheNoticeAndSendsNothing()
    {
        _viewModel.AskToEnterAsGuest();
        (int, bool) expectedGuestEntry = (NoServerCalls, false);

        _viewModel.CloseOpenDialog();

        Assert.Equal(expectedGuestEntry, (_accounts.ReceivedCalls().Count(), _viewModel.IsGuestNoticeOpen));
    }

    [Fact]
    public async Task LogIn_OutdatedClient_AsksToInstallTheNewVersion()
    {
        _accounts.LogIn(default!).ThrowsForAnyArgs(CreateOutdatedClient());
        _viewModel.Identifier = WellFormedNickname;
        _viewModel.Password = AnyPassword;

        await _viewModel.LogIn();

        Assert.Equal(Strings.LoginClientOutdated, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task LogIn_OutdatedClient_ClearsThePassword()
    {
        _accounts.LogIn(default!).ThrowsForAnyArgs(CreateOutdatedClient());
        _viewModel.Identifier = WellFormedNickname;
        _viewModel.Password = AnyPassword;

        await _viewModel.LogIn();

        Assert.Empty(_viewModel.Password);
    }

    [Fact]
    public async Task ConfirmGuestEntry_OutdatedClient_AsksToInstallTheNewVersion()
    {
        _accounts.EnterAsGuest().Throws(CreateOutdatedClient());
        _viewModel.AskToEnterAsGuest();

        await _viewModel.ConfirmGuestEntry();

        Assert.Equal(Strings.LoginClientOutdated, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ConfirmGuestEntry_EntryLimitReached_ProposesAnAccount()
    {
        var cause = new InvalidOperationException();
        _accounts.EnterAsGuest().Throws(new GuestEntryRejectedException(GuestRetryAfterMinutes, cause));
        _viewModel.AskToEnterAsGuest();

        await _viewModel.ConfirmGuestEntry();

        Assert.Equal(Strings.LoginGuestEntryLimit, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ConfirmGuestEntry_ConnectionLost_ShowsTheLoginConnectionLostDialog()
    {
        _accounts.EnterAsGuest().Throws(new ConnectionLostException());
        (string, string) expectedDialog =
            (nameof(Strings.DialogConnectionLostTitle), nameof(Strings.DialogConnectionLostMessage));
        _viewModel.AskToEnterAsGuest();

        await _viewModel.ConfirmGuestEntry();

        Assert.Equal(expectedDialog, (_viewModel.DialogTitleKey, _viewModel.DialogMessageKey));
    }

    [Fact]
    public async Task RetryLogIn_AfterUnreachableGuestEntry_EntersAsGuestAgain()
    {
        _accounts.EnterAsGuest().Throws(new ServerUnreachableException());
        _viewModel.AskToEnterAsGuest();
        await _viewModel.ConfirmGuestEntry();

        await _viewModel.RetryLogIn();

        _accounts.Received(2).EnterAsGuest();
    }

    [Fact]
    public async Task ConfirmGuestEntry_NoticeNotOpen_DoesNotContactServer()
    {
        await _viewModel.ConfirmGuestEntry();

        _accounts.DidNotReceive().EnterAsGuest();
    }

    [Fact]
    public async Task ConfirmGuestEntry_FailedEntry_ClosesTheNotice()
    {
        _accounts.EnterAsGuest().Throws(new ServerUnreachableException());
        _viewModel.AskToEnterAsGuest();

        await _viewModel.ConfirmGuestEntry();

        Assert.False(_viewModel.IsGuestNoticeOpen);
    }

    [Fact]
    public async Task ConfirmGuestEntry_ServerUnreachable_ShowsTheUnreachableDialog()
    {
        _accounts.EnterAsGuest().Throws(new ServerUnreachableException());
        _viewModel.AskToEnterAsGuest();

        await _viewModel.ConfirmGuestEntry();

        Assert.Equal(nameof(Strings.DialogServerUnreachableTitle), _viewModel.DialogTitleKey);
    }

    [Fact]
    public async Task ConfirmGuestEntry_ServerError_ShowsTheServerErrorDialog()
    {
        _accounts.EnterAsGuest().Throws(new ServerErrorException());
        _viewModel.AskToEnterAsGuest();

        await _viewModel.ConfirmGuestEntry();

        Assert.Equal(nameof(Strings.DialogServerErrorTitle), _viewModel.DialogTitleKey);
    }

    [Fact]
    public async Task ConfirmGuestEntry_EntryInProgress_KeepsTheScreenBusy()
    {
        using var serverAnswer = new ManualResetEventSlim();
        HoldGuestEntryUntil(serverAnswer);
        _viewModel.AskToEnterAsGuest();
        Task entry = _viewModel.ConfirmGuestEntry();

        bool isIdleDuringEntry = _viewModel.IsIdle;
        serverAnswer.Set();
        await entry;

        Assert.False(isIdleDuringEntry);
    }

    [Fact]
    public async Task AskToEnterAsGuest_EntryInProgress_KeepsTheNoticeClosed()
    {
        using var serverAnswer = new ManualResetEventSlim();
        HoldGuestEntryUntil(serverAnswer);
        _viewModel.AskToEnterAsGuest();
        Task entry = _viewModel.ConfirmGuestEntry();

        _viewModel.AskToEnterAsGuest();
        serverAnswer.Set();
        await entry;

        Assert.False(_viewModel.IsGuestNoticeOpen);
    }

    [Fact]
    public async Task AskToEnterAsGuest_AfterRejectedCredentials_ClearsTheNotice()
    {
        RejectCredentials();
        await _viewModel.LogIn();

        _viewModel.AskToEnterAsGuest();

        Assert.Empty(_viewModel.NoticeMessage);
    }

    [Fact]
    public async Task RetryLogIn_TwiceWhileEnteringAsGuest_ContactsTheServerOnce()
    {
        await FailGuestEntry();
        using var serverAnswer = new ManualResetEventSlim();
        HoldGuestEntryUntil(serverAnswer);
        _accounts.ClearReceivedCalls();
        Task firstRetry = _viewModel.RetryLogIn();

        Task secondRetry = _viewModel.RetryLogIn();
        serverAnswer.Set();
        await Task.WhenAll(firstRetry, secondRetry);

        _accounts.Received(1).EnterAsGuest();
    }

    [Fact]
    public async Task RetryLogIn_FailedLogInAfterGuestEntry_DoesNotEnterAsGuest()
    {
        await FailGuestEntry();
        _viewModel.CloseDialog();
        await OpenFailureDialog();
        _accounts.ClearReceivedCalls();

        await _viewModel.RetryLogIn();

        _accounts.DidNotReceive().EnterAsGuest();
    }

    private async Task FailGuestEntry()
    {
        _accounts.EnterAsGuest().Throws(new ServerUnreachableException());
        _viewModel.AskToEnterAsGuest();
        await _viewModel.ConfirmGuestEntry();
    }

    private void HoldGuestEntryUntil(ManualResetEventSlim serverAnswer)
    {
        LoggedInSession guestSession = CreateGuestSession(SpanishLanguageCode);
        _accounts.Configure().EnterAsGuest().Returns(guestSession);
        _accounts.When(accounts => accounts.EnterAsGuest()).Do(_ => serverAnswer.Wait());
    }

    private async Task OpenFailureDialog()
    {
        var cause = new InvalidOperationException();
        _accounts.LogIn(default!).ThrowsForAnyArgs(new ServerUnreachableException(cause));
        _viewModel.Identifier = WellFormedNickname;
        await _viewModel.LogIn();
    }

    private void RejectCredentials()
    {
        var cause = new InvalidOperationException();
        _accounts.LogIn(default!).ThrowsForAnyArgs(new InvalidCredentialsException(cause));
        _viewModel.Identifier = WellFormedNickname;
    }

    private void RestrictLogIn(AccountRestriction restriction)
    {
        var cause = new InvalidOperationException();
        _accounts.LogIn(default!).ThrowsForAnyArgs(new AccountRestrictedException(restriction, NoLockMinutes, cause));
    }

    private static OutdatedClientException CreateOutdatedClient()
    {
        var cause = new InvalidOperationException();
        return new OutdatedClientException(MinimumVersion, cause);
    }

    private static LoggedInSession CreateSpanishSession()
    {
        return new LoggedInSession(SessionToken, WellFormedNickname, SpanishLanguageCode);
    }

    private static LoggedInSession CreateGuestSession(string preferredLanguage)
    {
        var guestSession = new LoggedInSession(SessionToken, GuestNickname, preferredLanguage)
        {
            IsGuest = true,
        };
        return guestSession;
    }
}
