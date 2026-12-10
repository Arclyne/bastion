using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Registrations;
using Bastion.Client.Networking.Reports;
using Bastion.Client.Screens;
using Bastion.Client.Screens.Login;
using Bastion.Client.Screens.MainMenu.Chat;
using Bastion.Client.Tests.Fakes;
using Xunit;

namespace Bastion.Client.Tests.Screens.Login;

public sealed class TestLoginViewModel
{
    private const string AnyPassword = "any-password";
    private const string MalformedIdentifier = "marta@";
    private const string WellFormedNickname = "marta_muros";
    private const string WellFormedEmail = "marta@example.com";
    private const string PaddedNickname = " marta_muros ";
    private const int NoLogIns = 0;
    private const int OneLogIn = 1;
    private const string VerificationToken = "verification-token";
    private const int OneRegistrationShown = 1;
    private const int NoLockMinutes = 0;
    private const int NoGuestEntries = 0;
    private const int TwoGuestEntries = 2;
    private const int GuestRetryAfterMinutes = 12;
    private const string SpanishLanguageCode = "es-MX";

    private static readonly DateTime _expiresAt = new(2026, 11, 27, 18, 5, 0, DateTimeKind.Utc);

    private readonly FakeLanguageService _languages = new();
    private readonly FakeAccountClient _accounts = new();
    private readonly FakeNavigator _navigator = new();
    private readonly LoginViewModel _viewModel;

    public TestLoginViewModel()
    {
        _viewModel = new LoginViewModel(_languages, _accounts, _navigator)
        {
            Password = AnyPassword,
        };
    }

    [Fact]
    public async Task LogIn_TwoFactorAccount_ShowsTheCodeScreen()
    {
        var pendingVerification = new PendingVerification(VerificationToken, _expiresAt);
        var cause = new InvalidOperationException();
        _accounts.LogInFailure = new TwoFactorRequiredException(pendingVerification, cause);
        _viewModel.Identifier = WellFormedNickname;

        await _viewModel.LogIn();

        Assert.Equal(VerificationToken, _navigator.LastPendingVerification?.VerificationToken);
    }

    [Fact]
    public void OpenRegistration_AnyState_ShowsRegistration()
    {
        _viewModel.OpenRegistration();

        Assert.Equal(OneRegistrationShown, _navigator.RegistrationShownCount);
    }

    [Fact]
    public async Task LogIn_PendingAccount_ShowsVerificationForTrimmedIdentifier()
    {
        _viewModel.Identifier = PaddedNickname;
        RestrictLogIn(AccountRestriction.Pending);

        await _viewModel.LogIn();

        Assert.Equal(WellFormedNickname, _navigator.LastPendingAccount?.Identifier);
    }

    [Fact]
    public async Task LogIn_PendingAccount_ShowsCodeAsSent()
    {
        _viewModel.Identifier = WellFormedEmail;
        RestrictLogIn(AccountRestriction.Pending);

        await _viewModel.LogIn();

        Assert.Equal(VerificationCodeDelivery.Sent, _navigator.LastPendingAccount?.VerificationCodeDelivery);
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
    public void ShowSessionEnded_Always_AsksToSignInAgain()
    {
        _viewModel.ShowSessionEnded();

        Assert.Equal(Strings.LoginSessionEnded, _viewModel.NoticeMessage);
    }

    [Fact]
    public void ShowSanction_Suspension_ShowsSuspensionTitle()
    {
        var sanction = new SanctionAppliedEventArgs(SanctionReach.Account, _expiresAt);

        _viewModel.ShowSanction(sanction, TimeProvider.System);

        Assert.Equal(Strings.SanctionSuspendedTitle, _viewModel.NoticeTitle);
    }

    [Fact]
    public void ShowSanction_Suspension_ShowsWhenItEnds()
    {
        string localEnd = ChatTimeText.FormatMoment(_expiresAt, TimeProvider.System);
        string expectedMessage = string.Format(CultureInfo.CurrentCulture, Strings.SanctionSuspendedUntilFormat, localEnd);
        var sanction = new SanctionAppliedEventArgs(SanctionReach.Account, _expiresAt);

        _viewModel.ShowSanction(sanction, TimeProvider.System);

        Assert.Equal(expectedMessage, _viewModel.NoticeMessage);
    }

    [Fact]
    public void ShowSanction_Ban_ShowsBanNotice()
    {
        (NoticeTone, string) expectedNotice = (NoticeTone.Error, Strings.SanctionBannedMessage);
        var sanction = new SanctionAppliedEventArgs(SanctionReach.Account, endsAt: null);

        _viewModel.ShowSanction(sanction, TimeProvider.System);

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

        Assert.Equal(NoLogIns, _accounts.LogInCount);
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

        Assert.Equal(OneLogIn, _accounts.LogInCount);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public async Task LogIn_EnglishOrSpanishIdentifier_SendsSameIdentifier(string identifier)
    {
        _viewModel.Identifier = identifier;

        await _viewModel.LogIn();

        Assert.Equal(identifier, _accounts.LastCredentials?.Identifier);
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

        Assert.True(_navigator.LastSession?.IsGuest);
    }

    [Fact]
    public async Task ConfirmGuestEntry_GuestWithPreferredLanguage_KeepsTheClientLanguage()
    {
        _accounts.GuestPreferredLanguage = SpanishLanguageCode;
        SupportedLanguage languageBeforeEntry = _languages.CurrentLanguage;
        _viewModel.AskToEnterAsGuest();

        await _viewModel.ConfirmGuestEntry();

        Assert.Equal(languageBeforeEntry, _languages.CurrentLanguage);
    }

    [Fact]
    public void CancelGuestEntry_OpenNotice_ClosesTheNoticeAndSendsNothing()
    {
        _viewModel.AskToEnterAsGuest();
        (int, bool) expectedGuestEntry = (NoGuestEntries, false);

        _viewModel.CancelGuestEntry();

        Assert.Equal(expectedGuestEntry, (_accounts.GuestEntryCount, _viewModel.IsGuestNoticeOpen));
    }

    [Fact]
    public async Task ConfirmGuestEntry_EntryLimitReached_SaysToTryLater()
    {
        var cause = new InvalidOperationException();
        _accounts.GuestEntryFailure = new GuestEntryRejectedException(GuestRetryAfterMinutes, cause);
        _viewModel.AskToEnterAsGuest();

        await _viewModel.ConfirmGuestEntry();

        Assert.Equal(Strings.LoginGuestEntryLimit, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ConfirmGuestEntry_ConnectionLost_ShowsTheLoginConnectionLostDialog()
    {
        _accounts.GuestEntryFailure = new ConnectionLostException();
        (string, string) expectedDialog =
            (nameof(Strings.DialogConnectionLostTitle), nameof(Strings.DialogConnectionLostMessage));
        _viewModel.AskToEnterAsGuest();

        await _viewModel.ConfirmGuestEntry();

        Assert.Equal(expectedDialog, (_viewModel.DialogTitleKey, _viewModel.DialogMessageKey));
    }

    [Fact]
    public async Task RetryLogIn_AfterUnreachableGuestEntry_EntersAsGuestAgain()
    {
        _accounts.GuestEntryFailure = new ServerUnreachableException();
        _viewModel.AskToEnterAsGuest();
        await _viewModel.ConfirmGuestEntry();

        await _viewModel.RetryLogIn();

        Assert.Equal(TwoGuestEntries, _accounts.GuestEntryCount);
    }

    private void RestrictLogIn(AccountRestriction restriction)
    {
        var cause = new InvalidOperationException();
        _accounts.LogInFailure = new AccountRestrictedException(restriction, NoLockMinutes, cause);
    }
}
