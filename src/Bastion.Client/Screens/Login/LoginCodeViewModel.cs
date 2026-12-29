using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.Login;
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
    private readonly string _identifier;
    private readonly ILanguageService _languages;
    private readonly IAccountClient _accounts;
    private readonly INavigator _navigator;
    private bool _hasSentEmailCode;

    public LoginCodeViewModel(
        PendingVerification pendingVerification,
        string identifier,
        ILanguageService languages,
        IAccountClient accounts,
        INavigator navigator)
    {
        ArgumentNullException.ThrowIfNull(pendingVerification);
        ArgumentNullException.ThrowIfNull(identifier);
        ArgumentNullException.ThrowIfNull(languages);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(navigator);

        _pendingVerification = pendingVerification;
        _identifier = identifier;
        _languages = languages;
        _accounts = accounts;
        _navigator = navigator;
        DateTime expiresAt = pendingVerification.ExpiresAt;
        DateTime localExpiry = expiresAt.ToLocalTime();
        ExpiryText = FormatWithCurrentCulture(Strings.TwoFactorExpiryFormat, localExpiry);
        Code = string.Empty;
        NoticeTitle = string.Empty;
        NoticeMessage = string.Empty;
    }

    public string ExpiryText { get; }

    public string Code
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

    public TwoFactorCodeSource CodeSource
    {
        get => Get<TwoFactorCodeSource>();
        private set => Set(value);
    }

    [DependsOn(nameof(CodeSource))]
    public bool IsEmailCode
    {
        get
        {
            bool isEmailCode = CodeSource == TwoFactorCodeSource.Email;
            return isEmailCode;
        }
    }

    [DependsOn(nameof(CodeSource))]
    public string HintTextKey
    {
        get
        {
            string textKey = CodeSource switch
            {
                TwoFactorCodeSource.Authenticator => nameof(Strings.TwoFactorCodeHint),
                TwoFactorCodeSource.Email => nameof(Strings.TwoFactorEmailCodeSentHint),
                _ => throw new InvalidOperationException("Unsupported code source."),
            };
            return textKey;
        }
    }

    [DependsOn(nameof(CodeSource))]
    public string MissingCodeTextKey
    {
        get
        {
            string textKey = TwoFactorCodeEntry.ChooseMissingCodeKey(CodeSource);
            return textKey;
        }
    }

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

    private bool IsSendingEmailCode
    {
        get => Get<bool>();
        set => Set(value);
    }

    [DependsOn(nameof(IsBusy))]
    [DependsOn(nameof(IsSendingEmailCode))]
    public bool IsIdle => !IsBusy && !IsSendingEmailCode;

    [DependsOn(nameof(IsIdle))]
    [DependsOn(nameof(HasEnded))]
    public bool CanVerify => IsIdle && !HasEnded;

    [DependsOn(nameof(IsSendingEmailCode))]
    [DependsOn(nameof(CodeSource))]
    public string EmailCodeButtonTextKey
    {
        get
        {
            string textKey = IsSendingEmailCode
                ? nameof(Strings.TwoFactorEmailCodeSending)
                : TwoFactorCodeEntry.ChooseEmailCodeButtonKey(CodeSource);
            return textKey;
        }
    }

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

        string code = AuthenticatorCodePolicy.RemoveSpaces(Code);
        IsCodeMissing = code.Length == 0;
        IsCodeMalformed = !IsCodeMissing && !TwoFactorCodeEntry.IsWellFormed(CodeSource, code);
        if (HasCodeError)
        {
            return;
        }

        ClearNotice();
        IsBusy = true;
        Func<Task> submitCode = () => SubmitCode(code);
        try
        {
            await RunVerificationStep(submitCode);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task SendEmailCode()
    {
        if (!CanVerify)
        {
            return;
        }

        ClearNotice();
        IsSendingEmailCode = true;
        try
        {
            await RunVerificationStep(RequestEmailCode);
        }
        finally
        {
            IsSendingEmailCode = false;
        }
    }

    public void UseAuthenticator()
    {
        if (!CanVerify)
        {
            return;
        }

        CodeSource = TwoFactorCodeSource.Authenticator;
        Code = string.Empty;
        ClearNotice();
    }

    public void Cancel()
    {
        if (!HasEnded)
        {
            _ = Task.Run(AbandonLogIn);
        }

        _navigator.ReturnToLogin(_identifier);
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

    private async Task RunVerificationStep(Func<Task> step)
    {
        try
        {
            await step();
        }
        catch (LoginCodeRejectedException ex)
        {
            _logger.Warn($"The server turned down the second-factor code. Rejection={ex.Rejection}", ex);
            ShowRejection(ex.Rejection);
        }
        catch (EmailCodeNotSentException ex)
        {
            _logger.Warn($"The server did not send the email code. Reason={ex.Reason}", ex);
            ShowEmailCodeNotSent(ex);
        }
        catch (InvalidVerificationException ex)
        {
            _logger.Warn("The verification of the login is no longer valid.", ex);
            EndVerification(Strings.TwoFactorVerificationExpired);
        }
        catch (AccountRestrictedException ex)
        {
            _logger.Warn($"The account was restricted during the login. Restriction={ex.Restriction}", ex);
            EndRestrictedVerification(ex);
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

    private async Task SubmitCode(string code)
    {
        TwoFactorCodeSource codeSource = CodeSource;
        LoggedInSession session = await Task.Run(() => CompleteLogIn(code, codeSource));
        EnterMainMenu(session);
    }

    private LoggedInSession CompleteLogIn(string code, TwoFactorCodeSource codeSource)
    {
        if (codeSource == TwoFactorCodeSource.Email)
        {
            return _accounts.CompleteLogInWithEmailCode(_pendingVerification, code);
        }

        return _accounts.CompleteLogIn(_pendingVerification, code);
    }

    private async Task RequestEmailCode()
    {
        await Task.Run(SendLoginEmailCode);
        ShowEmailCodeSent();
    }

    private void SendLoginEmailCode()
    {
        _accounts.SendLoginEmailCode(_pendingVerification);
    }

    private void ShowEmailCodeSent()
    {
        if (IsEmailCode)
        {
            ShowNotice(NoticeTone.Success, Strings.VerificationResent);
        }

        _hasSentEmailCode = true;
        CodeSource = TwoFactorCodeSource.Email;
        Code = string.Empty;
    }

    private void ShowEmailCodeNotSent(EmailCodeNotSentException notSent)
    {
        if (TwoFactorCodeEntry.CanReturnToEmail(CodeSource, _hasSentEmailCode, notSent))
        {
            CodeSource = TwoFactorCodeSource.Email;
            Code = string.Empty;
        }

        ShowNotice(NoticeTone.Warning, TwoFactorCodeEntry.DescribeNotSent(notSent));
    }

    private void EnterMainMenu(LoggedInSession session)
    {
        Lookup<SupportedLanguage> foundLanguage = LanguageCatalog.FindPreferred(session.PreferredLanguage);
        if (foundLanguage.IsFound)
        {
            SupportedLanguage preferredLanguage = foundLanguage.GetValue();
            _languages.ChangeLanguage(preferredLanguage);
        }

        _navigator.ShowMainMenu(session);
    }

    private void ShowRejection(LoginCodeRejection rejection)
    {
        switch (rejection)
        {
            case LoginCodeRejection.WrongCode:
                ShowRejectedCode(TwoFactorCodeEntry.ChooseWrongCodeMessage(CodeSource));
                break;
            case LoginCodeRejection.CodeAlreadyUsed:
                ShowRejectedCode(Strings.TwoFactorCodeAlreadyUsed);
                break;
            case LoginCodeRejection.AttemptsExhausted:
                EndVerification(Strings.TwoFactorAttemptsExhausted);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported login rejection.");
        }
    }

    private void ShowRejectedCode(string message)
    {
        Code = string.Empty;
        ShowNotice(NoticeTone.Warning, message);
    }

    private void EndRestrictedVerification(AccountRestrictedException rejection)
    {
        if (rejection.Restriction == AccountRestriction.Banned)
        {
            EndVerification(Strings.SanctionBannedMessage);
            return;
        }

        if (rejection.Restriction == AccountRestriction.Suspended)
        {
            EndVerification(Strings.LoginAccountSanctioned);
            return;
        }

        string lockedMessage = FormatWithCurrentCulture(Strings.TwoFactorAccountLockedFormat, rejection.LockMinutes);
        EndVerification(lockedMessage);
    }

    private void EndVerification(string message)
    {
        HasEnded = true;
        Code = string.Empty;
        ShowNotice(NoticeTone.Error, message);
    }

    private void AbandonLogIn()
    {
        Action abandonLogIn = () => _accounts.AbandonLogIn(_pendingVerification);
        OneWayCall.RunQuietly(abandonLogIn, nameof(IAccountClient.AbandonLogIn));
    }
}
