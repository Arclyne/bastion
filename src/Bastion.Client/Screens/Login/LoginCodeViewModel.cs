using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.Login;

public sealed class LoginCodeViewModel : ViewModel
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(LoginCodeViewModel));

    private readonly PendingVerification _pendingVerification;
    private readonly ILanguageService _languages;
    private readonly IAccountClient _accounts;
    private readonly INavigator _navigator;

    public LoginCodeViewModel(
        PendingVerification pendingVerification,
        ILanguageService languages,
        IAccountClient accounts,
        INavigator navigator)
    {
        ArgumentNullException.ThrowIfNull(pendingVerification);
        ArgumentNullException.ThrowIfNull(languages);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(navigator);

        _pendingVerification = pendingVerification;
        _languages = languages;
        _accounts = accounts;
        _navigator = navigator;
        DateTime expiresAt = pendingVerification.ExpiresAt;
        DateTime localExpiry = expiresAt.ToLocalTime();
        ExpiryText = FormatWithCurrentCulture(Strings.TwoFactorExpiryFormat, localExpiry);
        AuthenticatorCode = string.Empty;
        NoticeTitle = string.Empty;
        NoticeMessage = string.Empty;
    }

    public string ExpiryText { get; }

    public string AuthenticatorCode
    {
        get => Get<string>();
        set
        {
            if (value is null || !Set(value))
            {
                return;
            }

            IsCodeMissing = false;
            IsCodeMalformed = false;
        }
    }

    public bool IsCodeMissing
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsCodeMalformed
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsCodeMissing))]
    [DependsOn(nameof(IsCodeMalformed))]
    public bool HasCodeError => IsCodeMissing || IsCodeMalformed;

    public bool HasEnded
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
    [DependsOn(nameof(HasEnded))]
    public bool CanVerify => !IsBusy && !HasEnded;

    [DependsOn(nameof(IsBusy))]
    public string VerifyButtonTextKey
    {
        get
        {
            string textKey = IsBusy ? nameof(Strings.TwoFactorVerifyButtonBusy) : nameof(Strings.TwoFactorVerifyButton);
            return textKey;
        }
    }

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

    public async Task Verify()
    {
        if (!CanVerify)
        {
            return;
        }

        string code = AuthenticatorCode.Trim();
        IsCodeMissing = code.Length == 0;
        IsCodeMalformed = !IsCodeMissing && !AuthenticatorCodePolicy.IsWellFormedCode(code);
        if (HasCodeError)
        {
            return;
        }

        ClearNotice();
        IsBusy = true;
        try
        {
            await SendCode(code);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void Cancel()
    {
        if (!HasEnded)
        {
            _ = Task.Run(AbandonLogIn);
        }

        _navigator.ShowLogin();
    }

    private static string FormatWithCurrentCulture(string format, object? argument)
    {
        return string.Format(CultureInfo.CurrentCulture, format, argument);
    }

    private void ClearNotice()
    {
        ShowNotice(NoticeTone.None, string.Empty);
    }

    private void ShowNotice(NoticeTone tone, string message)
    {
        NoticeTitle = string.Empty;
        NoticeMessage = message;
        NoticeTone = tone;
    }

    private async Task SendCode(string code)
    {
        try
        {
            LoggedInSession session = await Task.Run(() => CompleteLogIn(code));
            EnterMainMenu(session);
        }
        catch (TwoFactorRejectedException ex)
        {
            _logger.Warn($"The server turned down the authenticator code. Rejection={ex.Rejection}", ex);
            ShowRejection(ex.Rejection, ex.RemainingAttempts);
        }
        catch (InvalidVerificationException ex)
        {
            _logger.Warn("The verification of the login is no longer valid.", ex);
            EndVerification(Strings.TwoFactorVerificationExpired);
        }
        catch (AccountRestrictedException ex)
        {
            _logger.Warn($"The account was locked during the login. Restriction={ex.Restriction}", ex);
            string lockedMessage = FormatWithCurrentCulture(Strings.TwoFactorAccountLockedFormat, ex.LockMinutes);
            EndVerification(lockedMessage);
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Error("The server could not be reached.", ex);
            ShowNotice(NoticeTone.Error, Strings.TwoFactorServerFailure);
        }
        catch (ConnectionLostException ex)
        {
            _logger.Error("The connection with the server was lost.", ex);
            ShowNotice(NoticeTone.Error, Strings.TwoFactorServerFailure);
        }
        catch (ServerErrorException ex)
        {
            _logger.Error("The server could not complete the login.", ex);
            ShowNotice(NoticeTone.Error, Strings.TwoFactorServerFailure);
        }
    }

    private LoggedInSession CompleteLogIn(string code)
    {
        return _accounts.CompleteLogIn(_pendingVerification, code);
    }

    private void EnterMainMenu(LoggedInSession session)
    {
        Lookup<SupportedLanguage> foundLanguage = PreferredLanguageFinder.Find(session.PreferredLanguage);
        if (foundLanguage.IsFound)
        {
            SupportedLanguage preferredLanguage = foundLanguage.GetValue();
            _languages.ChangeLanguage(preferredLanguage);
        }

        _navigator.ShowMainMenu(session);
    }

    private void ShowRejection(TwoFactorRejection rejection, int remainingAttempts)
    {
        switch (rejection)
        {
            case TwoFactorRejection.WrongCode:
                ShowRejectedCode(Strings.TwoFactorWrongCodeFormat, remainingAttempts);
                break;
            case TwoFactorRejection.CodeAlreadyUsed:
                ShowRejectedCode(Strings.TwoFactorCodeAlreadyUsedFormat, remainingAttempts);
                break;
            case TwoFactorRejection.AttemptsExhausted:
                EndVerification(Strings.TwoFactorAttemptsExhausted);
                break;
            case TwoFactorRejection.GuestAccount:
                EndVerification(Strings.RegisteredAccountsOnly);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported login rejection.");
        }
    }

    private void ShowRejectedCode(string messageFormat, int remainingAttempts)
    {
        AuthenticatorCode = string.Empty;
        string message = FormatWithCurrentCulture(messageFormat, remainingAttempts);
        ShowNotice(NoticeTone.Warning, message);
    }

    private void EndVerification(string message)
    {
        HasEnded = true;
        AuthenticatorCode = string.Empty;
        ShowNotice(NoticeTone.Error, message);
    }

    private void AbandonLogIn()
    {
        Action abandonLogIn = () => _accounts.AbandonLogIn(_pendingVerification);
        OneWayCall.RunQuietly(abandonLogIn, nameof(IAccountClient.AbandonLogIn));
    }
}
