using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.Login;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Registrations;
using Bastion.Client.Screens.Registration;
using Bastion.Domain.Accounts;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.Login;

public sealed class LoginViewModel : ViewModel
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(LoginViewModel));

    private readonly ILanguageService _languages;
    private readonly IAccountClient _accounts;
    private readonly INavigator _navigator;
    private readonly TimeProvider _timeProvider;
    private bool _lastRequestWasGuestEntry;

    public LoginViewModel(
        ILanguageService languages,
        IAccountClient accounts,
        INavigator navigator,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(languages);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(navigator);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _languages = languages;
        _accounts = accounts;
        _navigator = navigator;
        _timeProvider = timeProvider;
        Identifier = string.Empty;
        Password = string.Empty;
        NoticeTitle = string.Empty;
        NoticeMessage = string.Empty;
        DialogTitleKey = string.Empty;
        DialogMessageKey = string.Empty;
        Set(languages.CurrentLanguage, nameof(SelectedLanguage));
    }

    public IReadOnlyList<SupportedLanguage> Languages => _languages.Languages;

    public SupportedLanguage SelectedLanguage
    {
        get => Get<SupportedLanguage>();
        set
        {
            if (value is null || !Set(value))
            {
                return;
            }

            _languages.ChangeLanguage(value);
            Password = string.Empty;
            ClearNotice();
        }
    }

    public string Identifier
    {
        get => Get<string>();
        set
        {
            if (value is null || !Set(value))
            {
                return;
            }

            IsIdentifierMissing = false;
            IsIdentifierMalformed = false;
        }
    }

    public string Password
    {
        get => Get<string>();
        set
        {
            if (value is null || !Set(value))
            {
                return;
            }

            IsPasswordMissing = false;
        }
    }

    public bool IsPasswordRevealed
    {
        get => Get<bool>();
        set => Set(value);
    }

    [DependsOn(nameof(IsPasswordRevealed))]
    public bool IsPasswordMasked => !IsPasswordRevealed;

    public bool IsIdentifierMissing
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsIdentifierMalformed
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsIdentifierMissing))]
    [DependsOn(nameof(IsIdentifierMalformed))]
    public bool HasIdentifierError => IsIdentifierMissing || IsIdentifierMalformed;

    public bool IsPasswordMissing
    {
        get => Get<bool>();
        private set => Set(value);
    }

    private bool IsBusy
    {
        get => Get<bool>();
        set => Set(value);
    }

    [DependsOn(nameof(IsBusy))]
    public bool IsIdle => !IsBusy;

    [DependsOn(nameof(IsBusy))]
    public string LogInButtonTextKey => IsBusy ? nameof(Strings.LoginButtonBusy) : nameof(Strings.LoginButton);

    public NoticeTone NoticeTone
    {
        get => Get<NoticeTone>();
        private set => Set(value);
    }

    [DependsOn(nameof(NoticeTone))]
    public bool HasNotice => NoticeTone != NoticeTone.None;

    public string NoticeTitle
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string NoticeMessage
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool IsDialogOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string DialogTitleKey
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string DialogMessageKey
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool CanRetry
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsGuestNoticeOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public async Task LogIn()
    {
        if (IsBusy || HasOpenDialog())
        {
            return;
        }

        MarkInvalidFields();
        if (HasIdentifierError || IsPasswordMissing)
        {
            return;
        }

        ClearNotice();
        _lastRequestWasGuestEntry = false;
        IsBusy = true;
        try
        {
            await RequestSession();
        }
        finally
        {
            IsBusy = false;
        }
    }

    public Task RetryLogIn()
    {
        CloseDialog();
        if (_lastRequestWasGuestEntry)
        {
            return EnterAsGuest();
        }

        return LogIn();
    }

    public void OpenRegistration()
    {
        _navigator.ShowRegistration();
    }

    public void ExitGame()
    {
        _logger.Info("The player closes the game from the login.");
        _navigator.ExitGame();
    }

    public void AskToEnterAsGuest()
    {
        if (IsBusy)
        {
            return;
        }

        ClearNotice();
        IsGuestNoticeOpen = true;
    }

    public Task ConfirmGuestEntry()
    {
        if (!IsGuestNoticeOpen)
        {
            return Task.CompletedTask;
        }

        IsGuestNoticeOpen = false;
        return EnterAsGuest();
    }

    public void ShowAccountVerified(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier);

        Identifier = identifier;
        ShowNotice(NoticeTone.Success, string.Empty, Strings.LoginAccountVerified);
    }

    public void ShowSessionEnded(LoggedInSession endedSession)
    {
        ArgumentNullException.ThrowIfNull(endedSession);

        string message = endedSession.IsGuest ? Strings.LoginGuestSessionEnded : Strings.LoginSessionEnded;
        ShowNotice(NoticeTone.Warning, string.Empty, message);
    }

    public void ShowTooManyAttempts()
    {
        ShowNotice(NoticeTone.Warning, Strings.LoginTooManyAttemptsTitle, Strings.LoginTooManyAttemptsMessage);
    }

    public void ShowSanction(LoggedInSession endedSession, SanctionAppliedEventArgs sanction, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(endedSession);
        ArgumentNullException.ThrowIfNull(sanction);
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (endedSession.IsGuest)
        {
            ShowNotice(NoticeTone.Error, Strings.SanctionGuestTitle, Strings.SanctionGuestMessage);
            return;
        }

        if (sanction.EndsAt is null)
        {
            ShowNotice(NoticeTone.Error, Strings.SanctionBannedTitle, Strings.SanctionBannedMessage);
            return;
        }

        string message = SuspensionText.DescribeEnd(sanction.EndsAt.Value, timeProvider);
        ShowNotice(NoticeTone.Error, Strings.SanctionSuspendedTitle, message);
    }

    public void CloseDialog()
    {
        IsDialogOpen = false;
    }

    public void CloseOpenDialog()
    {
        IsGuestNoticeOpen = false;
        CloseDialog();
    }

    public bool HasOpenDialog()
    {
        return IsDialogOpen || IsGuestNoticeOpen;
    }

    private void ClearNotice()
    {
        ShowNotice(NoticeTone.None, string.Empty, string.Empty);
    }

    private void ShowNotice(NoticeTone tone, string title, string message)
    {
        NoticeTitle = title;
        NoticeMessage = message;
        NoticeTone = tone;
    }

    private void MarkInvalidFields()
    {
        IsIdentifierMissing = string.IsNullOrWhiteSpace(Identifier);
        IsIdentifierMalformed = !IsIdentifierMissing && !IsWellFormedIdentifier();
        IsPasswordMissing = Password.Length == 0;
    }

    private bool IsWellFormedIdentifier()
    {
        string identifier = Identifier.Trim();
        return AccountPolicy.IsValidLoginIdentifier(identifier);
    }

    private async Task RequestSession()
    {
        try
        {
            string identifier = Identifier.Trim();
            var credentials = new LoginCredentials(identifier, Password);
            LoggedInSession session = await Task.Run(() => _accounts.LogIn(credentials));
            EnterMainMenu(session);
        }
        catch (InvalidCredentialsException ex)
        {
            _logger.Warn("The server turned down the credentials.", ex);
            Password = string.Empty;
            ShowNotice(NoticeTone.Error, string.Empty, Strings.LoginCredentialsRejected);
        }
        catch (AccountRestrictedException ex)
        {
            _logger.Warn($"The server turned down a restricted account. Restriction={ex.Restriction}", ex);
            Password = string.Empty;
            ShowRestriction(ex);
        }
        catch (OutdatedClientException ex)
        {
            _logger.Warn(
                $"The server turned down the login of this version of the game. MinimumVersion={ex.MinimumVersion}",
                ex);
            Password = string.Empty;
            ShowOutdatedClient();
        }
        catch (TwoFactorRequiredException ex)
        {
            _logger.Info("The account asks for the code of its authenticator app.", ex);
            AskForAuthenticatorCode(ex.PendingVerification);
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Error("The server could not be reached.", ex);
            ShowServerUnreachable();
        }
        catch (ConnectionLostException ex)
        {
            _logger.Error("The connection with the server was lost.", ex);
            ShowConnectionLost();
        }
        catch (ServerErrorException ex)
        {
            _logger.Error("The server could not complete the login.", ex);
            ShowServerError();
        }
    }

    private void AskForAuthenticatorCode(PendingVerification pendingVerification)
    {
        string identifier = Identifier.Trim();
        Password = string.Empty;
        _navigator.ShowLoginCode(pendingVerification, identifier);
    }

    private void EnterMainMenu(LoggedInSession session)
    {
        if (!session.IsGuest)
        {
            _languages.ShowAccountLanguage(session.PreferredLanguage);
        }

        _navigator.ShowMainMenu(session);
    }

    private void ShowRestriction(AccountRestrictedException rejection)
    {
        switch (rejection.Restriction)
        {
            case AccountRestriction.Locked:
                string lockedTitle = AccountLockText.DescribeLock(rejection.LockMinutes);
                ShowNotice(NoticeTone.Warning, lockedTitle, Strings.LoginAccountLockedMessage);
                break;
            case AccountRestriction.TooManyAttempts:
                ShowTooManyAttempts();
                break;
            case AccountRestriction.Pending:
                ShowEmailVerification();
                break;
            case AccountRestriction.Suspended:
                ShowSuspension(rejection.SuspendedUntil);
                break;
            case AccountRestriction.Banned:
                ShowNotice(NoticeTone.Error, Strings.SanctionBannedTitle, Strings.SanctionBannedMessage);
                break;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(rejection),
                    rejection.Restriction,
                    "Unsupported account restriction.");
        }
    }

    private void ShowSuspension(DateTime? suspendedUntil)
    {
        if (suspendedUntil is null)
        {
            ShowNotice(NoticeTone.Error, string.Empty, Strings.LoginAccountSanctioned);
            return;
        }

        string message = SuspensionText.DescribeEnd(suspendedUntil.Value, _timeProvider);
        ShowNotice(NoticeTone.Error, Strings.SanctionSuspendedTitle, message);
    }

    private void ShowEmailVerification()
    {
        string identifier = Identifier.Trim();
        var pendingAccount = new PendingAccount(identifier, VerificationCodeDelivery.Sent)
        {
            IsReturning = true,
        };
        _navigator.ShowEmailVerification(pendingAccount);
    }

    private void ShowServerUnreachable()
    {
        ShowDialog(
            nameof(Strings.DialogServerUnreachableTitle),
            nameof(Strings.DialogServerUnreachableMessage),
            canRetry: true);
    }

    private void ShowDialog(string titleKey, string messageKey, bool canRetry)
    {
        DialogTitleKey = titleKey;
        DialogMessageKey = messageKey;
        CanRetry = canRetry;
        IsDialogOpen = true;
    }

    private void ShowConnectionLost()
    {
        ShowDialog(
            nameof(Strings.DialogConnectionLostTitle),
            nameof(Strings.DialogConnectionLostMessage),
            canRetry: false);
    }

    private void ShowServerError()
    {
        ShowDialog(
            nameof(Strings.DialogServerErrorTitle),
            nameof(Strings.DialogServerErrorMessage),
            canRetry: false);
    }

    private async Task EnterAsGuest()
    {
        if (IsBusy)
        {
            return;
        }

        ClearNotice();
        _lastRequestWasGuestEntry = true;
        IsBusy = true;
        try
        {
            await RequestGuestSession();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RequestGuestSession()
    {
        try
        {
            LoggedInSession session = await Task.Run(() => _accounts.EnterAsGuest());
            EnterMainMenu(session);
        }
        catch (GuestEntryRejectedException ex)
        {
            _logger.Warn($"The server turned down the guest entry. RetryAfterMinutes={ex.RetryAfterMinutes}", ex);
            ShowGuestEntryLimit();
        }
        catch (OutdatedClientException ex)
        {
            _logger.Warn(
                $"The server turned down the guest entry of this version of the game. MinimumVersion={ex.MinimumVersion}",
                ex);
            ShowOutdatedClient();
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Error("The server could not be reached.", ex);
            ShowServerUnreachable();
        }
        catch (ConnectionLostException ex)
        {
            _logger.Error("The connection with the server was lost.", ex);
            ShowConnectionLost();
        }
        catch (ServerErrorException ex)
        {
            _logger.Error("The server could not complete the guest entry.", ex);
            ShowServerError();
        }
    }

    private void ShowOutdatedClient()
    {
        ShowNotice(NoticeTone.Warning, string.Empty, Strings.LoginClientOutdated);
    }

    private void ShowGuestEntryLimit()
    {
        ShowNotice(NoticeTone.Warning, string.Empty, Strings.LoginGuestEntryLimit);
    }
}
