using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Registrations;
using Bastion.Domain.Accounts;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.Registration;

public sealed class EmailVerificationViewModel : ViewModel
{
    private const int VisibleLocalPartLength = 2;
    private const string HiddenPart = "***";
    private const char EmailSeparator = '@';
    private const string WaitFormat = @"m\:ss";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(EmailVerificationViewModel));

    private readonly PendingAccount _pendingAccount;
    private readonly IRegistrationClient _registrations;
    private readonly INavigator _navigator;
    private bool _isOutcomeUnknown;
    private Func<Task> _requestToRetry;

    public EmailVerificationViewModel(
        PendingAccount pendingAccount,
        IRegistrationClient registrations,
        INavigator navigator)
    {
        ArgumentNullException.ThrowIfNull(pendingAccount);
        ArgumentNullException.ThrowIfNull(registrations);
        ArgumentNullException.ThrowIfNull(navigator);

        _pendingAccount = pendingAccount;
        _registrations = registrations;
        _navigator = navigator;
        _requestToRetry = Verify;
        IntroMessage = ComposeIntroMessage(pendingAccount);
        Code = string.Empty;
        NoticeTitle = string.Empty;
        NoticeMessage = string.Empty;
        DialogTitleKey = string.Empty;
        DialogMessageKey = string.Empty;
    }

    public string IntroMessage
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string Code
    {
        get => Get<string>();
        set
        {
            if (Set(value))
            {
                IsCodeMalformed = false;
            }
        }
    }

    public bool IsCodeMalformed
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

    public async Task Verify()
    {
        if (IsBusy)
        {
            return;
        }

        string enteredCode = AuthenticatorCodePolicy.RemoveSpaces(Code);
        if (!VerificationCodePolicy.IsValid(enteredCode))
        {
            IsCodeMalformed = true;
            return;
        }

        ClearNotice();
        IsBusy = true;
        try
        {
            await SubmitCode(enteredCode);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ResendCode()
    {
        if (IsBusy)
        {
            return;
        }

        ClearNotice();
        IsCodeMalformed = false;
        IsBusy = true;
        try
        {
            await RequestNewCode();
        }
        finally
        {
            IsBusy = false;
        }
    }

    public Task RetryRequest()
    {
        CloseDialog();
        return _requestToRetry();
    }

    public void CloseDialog()
    {
        IsDialogOpen = false;
        if (_isOutcomeUnknown)
        {
            _navigator.ReturnToLogin(_pendingAccount.Identifier);
        }
    }

    public void VerifyLater()
    {
        _navigator.ReturnToLogin(_pendingAccount.Identifier);
    }

    private static string ComposeIntroMessage(PendingAccount pendingAccount)
    {
        if (pendingAccount.VerificationCodeDelivery == VerificationCodeDelivery.NotSent)
        {
            return Strings.VerificationNotSent;
        }

        return ComposeSentMessage(pendingAccount);
    }

    private static string ComposeSentMessage(PendingAccount pendingAccount)
    {
        string shownIdentifier = MaskIdentifier(pendingAccount.Identifier);
        string introFormat = ChooseIntroFormat(pendingAccount);
        return string.Format(CultureInfo.CurrentCulture, introFormat, shownIdentifier);
    }

    private static string MaskIdentifier(string identifier)
    {
        string shownIdentifier = identifier;
        int separatorIndex = identifier.IndexOf(EmailSeparator, StringComparison.Ordinal);
        if (separatorIndex > 0)
        {
            int visibleLength = Math.Min(VisibleLocalPartLength, separatorIndex - 1);
            string visibleStart = identifier[..visibleLength];
            string domainPart = identifier[separatorIndex..];
            shownIdentifier = visibleStart + HiddenPart + domainPart;
        }

        return shownIdentifier;
    }

    private static string ChooseIntroFormat(PendingAccount pendingAccount)
    {
        if (!pendingAccount.IsReturning)
        {
            return Strings.VerificationSentFormat;
        }

        if (HasEmailSeparator(pendingAccount.Identifier))
        {
            return Strings.VerificationPendingEmailFormat;
        }

        return Strings.VerificationPendingNicknameFormat;
    }

    private static bool HasEmailSeparator(string identifier)
    {
        int separatorIndex = identifier.IndexOf(EmailSeparator, StringComparison.Ordinal);
        return separatorIndex > 0;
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

    private async Task SubmitCode(string enteredCode)
    {
        try
        {
            await Task.Run(() => _registrations.VerifyEmail(_pendingAccount.Identifier, enteredCode));
            _navigator.ShowLoginAfterVerification(_pendingAccount.Identifier);
        }
        catch (EmailVerificationRejectedException ex)
        {
            _logger.Warn($"The server turned down the verification code. Rejection={ex.Rejection}", ex);
            ShowVerificationRejection(ex.Rejection);
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Error("The server could not be reached.", ex);
            _requestToRetry = Verify;
            ShowDialog(
                nameof(Strings.DialogServerUnreachableTitle),
                nameof(Strings.DialogServerUnreachableMessage),
                canRetry: true);
        }
        catch (ConnectionLostException ex)
        {
            _logger.Error("The connection was lost while the code was being checked.", ex);
            _isOutcomeUnknown = true;
            ShowDialog(
                nameof(Strings.DialogConnectionLostTitle),
                nameof(Strings.VerificationOutcomeUnknown),
                canRetry: false);
        }
        catch (ServerErrorException ex)
        {
            _logger.Error("The server could not check the verification code.", ex);
            ShowDialog(
                nameof(Strings.DialogServerErrorTitle),
                nameof(Strings.VerificationServerError),
                canRetry: false);
        }
    }

    private void ShowVerificationRejection(EmailVerificationRejection rejection)
    {
        switch (rejection)
        {
            case EmailVerificationRejection.Invalid:
                ShowWarning(Strings.VerificationCodeRejected);
                break;
            case EmailVerificationRejection.Expired:
                ShowWarning(Strings.VerificationCodeExpired);
                break;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(rejection),
                    rejection,
                    "Unsupported email verification rejection.");
        }
    }

    private void ShowWarning(string message)
    {
        ShowNotice(NoticeTone.Warning, string.Empty, message);
    }

    private void ShowDialog(string titleKey, string messageKey, bool canRetry)
    {
        DialogTitleKey = titleKey;
        DialogMessageKey = messageKey;
        CanRetry = canRetry;
        IsDialogOpen = true;
    }

    private async Task RequestNewCode()
    {
        try
        {
            VerificationCodeDelivery delivery = await Task.Run(
                () => _registrations.ResendVerificationCode(_pendingAccount.Identifier));
            ShowResendResult(delivery);
        }
        catch (EmailVerificationResendThrottledException ex)
        {
            _logger.Warn("The server asked to wait before sending another code.", ex);
            ShowResendWait(ex.RetryDelay);
        }
        catch (EmailVerificationRejectedException ex)
        {
            _logger.Warn("The server found no pending account to send a code to.", ex);
            ShowWarning(Strings.VerificationAccountNotPending);
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Error("The server could not be reached.", ex);
            _requestToRetry = ResendCode;
            ShowDialog(
                nameof(Strings.DialogServerUnreachableTitle),
                nameof(Strings.DialogServerUnreachableMessage),
                canRetry: true);
        }
        catch (ConnectionLostException ex)
        {
            _logger.Error("The connection was lost while a new code was being sent.", ex);
            ShowDialog(
                nameof(Strings.DialogConnectionLostTitle),
                nameof(Strings.DialogConnectionLostMessage),
                canRetry: false);
        }
        catch (ServerErrorException ex)
        {
            _logger.Error("The server could not send a new verification code.", ex);
            ShowDialog(
                nameof(Strings.DialogServerErrorTitle),
                nameof(Strings.VerificationResendFailed),
                canRetry: false);
        }
    }

    private void ShowResendResult(VerificationCodeDelivery delivery)
    {
        if (delivery == VerificationCodeDelivery.Sent)
        {
            IntroMessage = ComposeSentMessage(_pendingAccount);
            ShowNotice(NoticeTone.Success, string.Empty, Strings.RegistrationCodeResent);
        }
        else
        {
            ShowWarning(Strings.VerificationResendFailed);
        }
    }

    private void ShowResendWait(TimeSpan retryDelay)
    {
        double roundedUpSeconds = Math.Ceiling(retryDelay.TotalSeconds);
        var shownWait = TimeSpan.FromSeconds(roundedUpSeconds);
        string waitText = shownWait.ToString(WaitFormat, CultureInfo.InvariantCulture);
        string message = string.Format(CultureInfo.CurrentCulture, Strings.RegistrationResendWaitFormat, waitText);
        ShowWarning(message);
    }
}
