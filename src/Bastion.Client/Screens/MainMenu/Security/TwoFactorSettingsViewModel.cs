using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.TwoFactor;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Sessions;
using Bastion.Domain.Accounts;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Security;

public sealed class TwoFactorSettingsViewModel : ViewModel, IDisposable
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(TwoFactorSettingsViewModel));

    private readonly LoggedInSession _session;
    private readonly ITwoFactorClient _twoFactor;
    private readonly TwoFactorCountdown _countdown;
    private PendingVerification? _pendingVerification;
    private bool _canHaveEmailCode;
    private bool _hasEmailCode;

    public TwoFactorSettingsViewModel(LoggedInSession session, ITwoFactorClient twoFactor, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(twoFactor);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _session = session;
        _twoFactor = twoFactor;
        _countdown = new TwoFactorCountdown(timeProvider);
        _countdown.Ticked += HandleCountdownTick;
        Password = string.Empty;
        Code = string.Empty;
        SetupUri = string.Empty;
        ManualEntryKeyText = string.Empty;
        TimeLeftText = string.Empty;
        NoticeMessage = string.Empty;
    }

    public event EventHandler? AccountLocked;

    public event EventHandler? SessionEnded;

    public bool IsOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public TwoFactorSettingsStep Step
    {
        get => Get<TwoFactorSettingsStep>();
        private set => Set(value);
    }

    [DependsOn(nameof(Step))]
    public bool IsOverviewStep => Step == TwoFactorSettingsStep.Overview;

    [DependsOn(nameof(Step))]
    public bool IsPasswordStep => Step == TwoFactorSettingsStep.Password;

    [DependsOn(nameof(Step))]
    public bool IsCodeStep => Step == TwoFactorSettingsStep.Code;

    [DependsOn(nameof(IsOpen))]
    [DependsOn(nameof(Step))]
    public bool IsDialogOpen => IsOpen && !IsOverviewStep;

    public bool IsTwoFactorEnabled
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsStatusKnown
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsEnabling
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(Step))]
    [DependsOn(nameof(IsEnabling))]
    public bool ShowsQrCode => IsCodeStep && IsEnabling;

    public TwoFactorCodeSource CodeSource
    {
        get => Get<TwoFactorCodeSource>();
        private set => Set(value);
    }

    [DependsOn(nameof(Step))]
    [DependsOn(nameof(IsEnabling))]
    public bool OffersEmailCode
    {
        get
        {
            bool isEmailCodeOffered = IsCodeStep && !IsEnabling;
            return isEmailCodeOffered;
        }
    }

    [DependsOn(nameof(OffersEmailCode))]
    [DependsOn(nameof(CodeSource))]
    public bool OffersAuthenticator
    {
        get
        {
            bool isAuthenticatorOffered = OffersEmailCode && CodeSource == TwoFactorCodeSource.Email;
            return isAuthenticatorOffered;
        }
    }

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

    [DependsOn(nameof(CodeSource))]
    public string MissingCodeTextKey
    {
        get
        {
            string textKey = TwoFactorCodeEntry.ChooseMissingCodeKey(CodeSource);
            return textKey;
        }
    }

    [DependsOn(nameof(IsStatusKnown))]
    [DependsOn(nameof(IsBusy))]
    [DependsOn(nameof(IsTwoFactorEnabled))]
    public string StatusTextKey
    {
        get
        {
            if (!IsStatusKnown)
            {
                string unknownTextKey = IsBusy
                    ? nameof(Strings.TwoFactorStatusLoading)
                    : nameof(Strings.TwoFactorStatusUnknown);
                return unknownTextKey;
            }

            string textKey = IsTwoFactorEnabled ? nameof(Strings.TwoFactorStatusOn) : nameof(Strings.TwoFactorStatusOff);
            return textKey;
        }
    }

    [DependsOn(nameof(IsStatusKnown))]
    [DependsOn(nameof(IsBusy))]
    public bool ShowsChangeButton => IsStatusKnown || !IsBusy;

    [DependsOn(nameof(IsStatusKnown))]
    [DependsOn(nameof(IsTwoFactorEnabled))]
    public string ChangeButtonTextKey
    {
        get
        {
            if (!IsStatusKnown)
            {
                return nameof(Strings.CommonRetryButton);
            }

            string textKey = IsTwoFactorEnabled
                ? nameof(Strings.TwoFactorDisableButton)
                : nameof(Strings.TwoFactorEnableButton);
            return textKey;
        }
    }

    [DependsOn(nameof(IsEnabling))]
    public string ExplanationTextKey
    {
        get
        {
            string textKey = IsEnabling
                ? nameof(Strings.TwoFactorEnableExplanation)
                : nameof(Strings.TwoFactorDisableExplanation);
            return textKey;
        }
    }

    [DependsOn(nameof(IsBusy))]
    [DependsOn(nameof(IsSendingEmailCode))]
    [DependsOn(nameof(IsEnabling))]
    public string ConfirmCodeButtonTextKey
    {
        get
        {
            if (IsBusy && !IsSendingEmailCode)
            {
                return nameof(Strings.TwoFactorVerifyButtonBusy);
            }

            string textKey = IsEnabling
                ? nameof(Strings.TwoFactorEnableButton)
                : nameof(Strings.TwoFactorDisableButton);
            return textKey;
        }
    }

    [DependsOn(nameof(IsEnabling))]
    [DependsOn(nameof(CodeSource))]
    public string CodeHintTextKey
    {
        get
        {
            if (IsEnabling)
            {
                return nameof(Strings.TwoFactorScanHint);
            }

            string textKey = CodeSource switch
            {
                TwoFactorCodeSource.Authenticator => nameof(Strings.TwoFactorDisableHint),
                TwoFactorCodeSource.Email => nameof(Strings.TwoFactorDisableEmailHint),
                _ => throw new InvalidOperationException("Unsupported code source."),
            };
            return textKey;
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
            ClearNotice();
        }
    }

    public bool IsPasswordMissing
    {
        get => Get<bool>();
        private set => Set(value);
    }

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
            ClearNotice();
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

    public string SetupUri
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string ManualEntryKeyText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string TimeLeftText
    {
        get => Get<string>();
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
    public bool IsIdle => !IsBusy;

    public NoticeTone NoticeTone
    {
        get => Get<NoticeTone>();
        private set => Set(value);
    }

    private bool HasNotice => NoticeTone != NoticeTone.None;

    [DependsOn(nameof(NoticeTone))]
    [DependsOn(nameof(Step))]
    public bool HasOverviewNotice => HasNotice && IsOverviewStep;

    [DependsOn(nameof(NoticeTone))]
    [DependsOn(nameof(Step))]
    public bool HasStepNotice => HasNotice && !IsOverviewStep;

    public string NoticeMessage
    {
        get => Get<string>();
        private set => Set(value);
    }

    public async Task Open()
    {
        if (IsOpen)
        {
            return;
        }

        ReturnToOverview();
        IsOpen = true;
        if (IsBusy)
        {
            return;
        }

        await RunStep(LoadStatus);
    }

    public async Task RetryStatus()
    {
        if (IsBusy || IsStatusKnown)
        {
            return;
        }

        await RunStep(LoadStatus);
    }

    public void BeginChange()
    {
        if (IsBusy || !IsStatusKnown || Step != TwoFactorSettingsStep.Overview)
        {
            return;
        }

        ClearNotice();
        IsEnabling = !IsTwoFactorEnabled;
        Step = TwoFactorSettingsStep.Password;
    }

    public async Task ConfirmPassword()
    {
        if (IsBusy || Step != TwoFactorSettingsStep.Password)
        {
            return;
        }

        IsPasswordMissing = Password.Length == 0;
        if (IsPasswordMissing)
        {
            ClearNotice();
            return;
        }

        string password = Password;
        Password = string.Empty;
        Func<Task> submitPassword = () => SubmitPassword(password);
        await RunStep(submitPassword);
    }

    public async Task ConfirmCode()
    {
        if (IsBusy || _pendingVerification is null)
        {
            return;
        }

        PendingVerification pendingVerification = _pendingVerification;
        string code = AuthenticatorCodePolicy.RemoveSpaces(Code);
        IsCodeMissing = code.Length == 0;
        IsCodeMalformed = !IsCodeMissing && !TwoFactorCodeEntry.IsWellFormed(CodeSource, code);
        if (HasCodeError)
        {
            ClearNotice();
            return;
        }

        Func<Task> submitCode = () => SubmitCode(pendingVerification, code);
        Func<Task> checkCode = () => RunCodeStep(submitCode);
        await RunStep(checkCode);
    }

    public async Task SendEmailCode()
    {
        if (IsBusy || _pendingVerification is null || IsEnabling)
        {
            return;
        }

        PendingVerification pendingVerification = _pendingVerification;
        Func<Task> requestEmailCode = () => RequestEmailCode(pendingVerification);
        Func<Task> sendEmailCode = () => RunCodeStep(requestEmailCode);
        IsSendingEmailCode = true;
        try
        {
            await RunStep(sendEmailCode);
        }
        finally
        {
            IsSendingEmailCode = false;
        }
    }

    public void UseAuthenticator()
    {
        if (IsBusy)
        {
            return;
        }

        CodeSource = TwoFactorCodeSource.Authenticator;
        ResetCode();
        ClearNotice();
    }

    public void Cancel()
    {
        if (IsBusy)
        {
            return;
        }

        AbandonPendingChange();
        ReturnToOverview();
    }

    public void Close()
    {
        if (IsBusy && !IsOverviewStep)
        {
            return;
        }

        CloseDialog();
    }

    public void Dispose()
    {
        CloseDialog();
        _countdown.Dispose();
    }

    private void CloseDialog()
    {
        AbandonPendingChange();
        ReturnToOverview();
        IsOpen = false;
    }

    private void ReturnToOverview()
    {
        _pendingVerification = null;
        ClearNotice();
        _countdown.Stop();
        ResetPassword();
        ResetCode();
        SetupUri = string.Empty;
        ManualEntryKeyText = string.Empty;
        CodeSource = TwoFactorCodeSource.Authenticator;
        Step = TwoFactorSettingsStep.Overview;
    }

    private void ResetPassword()
    {
        Password = string.Empty;
        IsPasswordMissing = false;
    }

    private void ResetCode()
    {
        Code = string.Empty;
        IsCodeMissing = false;
        IsCodeMalformed = false;
    }

    private async Task RunStep(Func<Task> step)
    {
        ClearNotice();
        IsBusy = true;
        try
        {
            await step();
        }
        catch (TwoFactorRejectedException ex)
        {
            _logger.Warn($"The server turned down the second-factor change. Rejection={ex.Rejection}", ex);
            ShowRejection(ex.Rejection);
        }
        catch (EmailCodeNotSentException ex)
        {
            _logger.Warn($"The server did not send the email code. Reason={ex.Reason}", ex);
            ShowEmailCodeNotSent(ex);
        }
        catch (AccountRestrictedException ex)
        {
            _logger.Warn($"The account was locked during the second-factor change. Restriction={ex.Restriction}", ex);
            ShowLock(ex);
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The session ended during the second-factor change.", ex);
            CloseDialog();
            SessionEnded?.Invoke(this, EventArgs.Empty);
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
            _logger.Error("The server could not change the second factor.", ex);
            ShowNotice(NoticeTone.Error, Strings.TwoFactorServerFailure);
        }
        finally
        {
            IsBusy = false;
            _countdown.Refresh();
        }
    }

    private async Task RunCodeStep(Func<Task> step)
    {
        try
        {
            await step();
        }
        catch (InvalidVerificationException ex)
        {
            _logger.Warn("The verification of the second-factor change is no longer valid.", ex);
            await ConfirmEndedStep();
        }
    }

    public void ClearNotice()
    {
        ShowNotice(NoticeTone.None, string.Empty);
    }

    private void ShowNotice(NoticeTone tone, string message)
    {
        NoticeMessage = message;
        NoticeTone = tone;
    }

    private static string FormatWithCurrentCulture(string format, object? argument)
    {
        return string.Format(CultureInfo.CurrentCulture, format, argument);
    }

    private void ShowLock(AccountRestrictedException rejection)
    {
        if (rejection.Restriction == AccountRestriction.TooManyAttempts)
        {
            CloseDialog();
            AccountLocked?.Invoke(this, EventArgs.Empty);
            return;
        }

        string lockedMessage = AccountLockText.DescribeWait(rejection.LockMinutes);
        EndChange(lockedMessage);
    }

    private async Task LoadStatus()
    {
        string sessionToken = _session.Token;
        IsStatusKnown = false;
        bool isTwoFactorEnabled = await Task.Run(() => _twoFactor.IsTwoFactorEnabled(sessionToken));
        ShowStatus(isTwoFactorEnabled);
    }

    private void ShowStatus(bool isTwoFactorEnabled)
    {
        IsTwoFactorEnabled = isTwoFactorEnabled;
        IsStatusKnown = true;
    }

    private async Task SubmitPassword(string password)
    {
        string sessionToken = _session.Token;
        if (IsEnabling)
        {
            AuthenticatorSetup setup = await Task.Run(() => _twoFactor.StartEnablingTwoFactor(sessionToken, password));
            ShowSetup(setup);
            return;
        }

        PendingVerification pendingVerification =
            await Task.Run(() => _twoFactor.StartDisablingTwoFactor(sessionToken, password));
        ShowCodeStep(pendingVerification);
    }

    private void ShowSetup(AuthenticatorSetup setup)
    {
        SetupUri = setup.SetupUri;
        ManualEntryKeyText = FormatWithCurrentCulture(Strings.TwoFactorManualKeyFormat, setup.ManualEntryKey);
        ShowCodeStep(setup.PendingVerification);
    }

    private void ShowCodeStep(PendingVerification pendingVerification)
    {
        _pendingVerification = pendingVerification;
        if (!IsOpen)
        {
            CloseDialog();
            return;
        }

        _canHaveEmailCode = false;
        _hasEmailCode = false;
        ResetCode();
        CodeSource = TwoFactorCodeSource.Authenticator;
        _countdown.Start();
        TimeLeftText = _countdown.DescribeTimeLeft();
        Step = TwoFactorSettingsStep.Code;
    }

    private async Task SubmitCode(PendingVerification pendingVerification, string code)
    {
        Action completeChange = CreateCompletion(pendingVerification, code);
        try
        {
            await Task.Run(completeChange);
        }
        catch (ConnectionLostException ex)
        {
            _logger.Error("The answer to the second-factor change was lost.", ex);
            await ConfirmLostChange();
            return;
        }
        catch (ServerErrorException ex)
        {
            _logger.Error("The server failed while it was changing the second factor.", ex);
            await ConfirmFailedChange();
            return;
        }

        FinishChange();
    }

    private async Task ConfirmLostChange()
    {
        await EndWithStatus(FinishChange);
    }

    private async Task ConfirmEndedStep()
    {
        bool hasUnconfirmedChange = !IsStatusKnown;
        Action showChange = hasUnconfirmedChange ? FinishChange : ShowChangedElsewhere;
        await EndWithStatus(showChange);
    }

    private async Task EndWithStatus(Action showChange)
    {
        string failureMessage = DescribeEndedStep();
        ReturnToOverview();
        await LoadStatus();
        if (IsTwoFactorEnabled == IsEnabling)
        {
            showChange();
            return;
        }

        EndChange(failureMessage);
    }

    private string DescribeEndedStep()
    {
        bool isTimeUp = _countdown.MeasureTimeLeft() <= TwoFactorCountdown.Tick;
        return isTimeUp ? DescribeRestart(Strings.TwoFactorTimeUpFormat) : Strings.TwoFactorChangeFailed;
    }

    private string DescribeRestart(string format)
    {
        string buttonText = IsEnabling ? Strings.TwoFactorEnableButton : Strings.TwoFactorDisableButton;
        return FormatWithCurrentCulture(format, buttonText);
    }

    private void ShowChangedElsewhere()
    {
        ShowAlreadyChanged(IsEnabling);
    }

    private async Task ConfirmFailedChange()
    {
        await LoadStatus();
        if (IsTwoFactorEnabled == IsEnabling)
        {
            FinishChange();
            return;
        }

        ShowNotice(NoticeTone.Error, Strings.TwoFactorServerFailure);
    }

    private Action CreateCompletion(PendingVerification pendingVerification, string code)
    {
        string sessionToken = _session.Token;
        if (IsEnabling)
        {
            Action completeEnabling = () => _twoFactor.CompleteEnablingTwoFactor(sessionToken, pendingVerification, code);
            return completeEnabling;
        }

        if (CodeSource == TwoFactorCodeSource.Email)
        {
            Action completeWithEmail = () => _twoFactor.CompleteDisablingWithEmailCode(
                sessionToken,
                pendingVerification,
                code);
            return completeWithEmail;
        }

        Action completeDisabling = () => _twoFactor.CompleteDisablingTwoFactor(sessionToken, pendingVerification, code);
        return completeDisabling;
    }

    private async Task RequestEmailCode(PendingVerification pendingVerification)
    {
        string sessionToken = _session.Token;
        try
        {
            await Task.Run(() => _twoFactor.SendRemovalEmailCode(sessionToken, pendingVerification));
        }
        catch (ConnectionLostException)
        {
            _canHaveEmailCode = true;
            _hasEmailCode = false;
            throw;
        }

        ShowEmailCodeSent();
    }

    private void ShowEmailCodeSent()
    {
        bool isAnotherCode = CodeSource == TwoFactorCodeSource.Email;
        _canHaveEmailCode = true;
        _hasEmailCode = true;
        CodeSource = TwoFactorCodeSource.Email;
        ResetCode();
        if (isAnotherCode)
        {
            ShowNotice(NoticeTone.Success, Strings.VerificationResent);
        }
    }

    private void ShowEmailCodeNotSent(EmailCodeNotSentException notSent)
    {
        if (TwoFactorCodeEntry.CanReturnToEmail(CodeSource, _canHaveEmailCode))
        {
            CodeSource = TwoFactorCodeSource.Email;
            ResetCode();
        }

        ShowNotice(NoticeTone.Warning, TwoFactorCodeEntry.DescribeNotSent(notSent, _hasEmailCode));
    }

    private void FinishChange()
    {
        ShowStatus(IsEnabling);
        string message = IsEnabling ? Strings.TwoFactorEnabledNotice : Strings.TwoFactorDisabledNotice;
        ReturnToOverview();
        ShowNotice(NoticeTone.Success, message);
    }

    private void ShowRejection(TwoFactorRejection rejection)
    {
        switch (rejection)
        {
            case TwoFactorRejection.WrongPassword:
                ShowNotice(NoticeTone.Warning, Strings.TwoFactorWrongPassword);
                break;
            case TwoFactorRejection.AlreadyEnabled:
                ShowAlreadyChanged(isTwoFactorEnabled: true);
                break;
            case TwoFactorRejection.AlreadyDisabled:
                ShowAlreadyChanged(isTwoFactorEnabled: false);
                break;
            case TwoFactorRejection.WrongCode:
                ShowRejectedCode(TwoFactorCodeEntry.ChooseWrongCodeMessage(CodeSource));
                break;
            case TwoFactorRejection.CodeAlreadyUsed:
                ShowRejectedCode(Strings.TwoFactorCodeAlreadyUsed);
                break;
            case TwoFactorRejection.AttemptsExhausted:
                EndChange(ChooseExhaustedMessage());
                break;
            case TwoFactorRejection.GuestAccount:
                EndChange(Strings.RegisteredAccountsOnly);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported second-factor rejection.");
        }
    }

    private string ChooseExhaustedMessage()
    {
        bool canNameButton = IsStatusKnown && CodeSource == TwoFactorCodeSource.Authenticator;
        return canNameButton
            ? DescribeRestart(Strings.TwoFactorAppAttemptsExhaustedFormat)
            : Strings.TwoFactorAttemptsExhausted;
    }

    private void ShowAlreadyChanged(bool isTwoFactorEnabled)
    {
        ShowStatus(isTwoFactorEnabled);
        ReturnToOverview();
        ShowNotice(NoticeTone.Warning, Strings.TwoFactorAlreadyChanged);
    }

    private void ShowRejectedCode(string message)
    {
        ResetCode();
        ShowNotice(NoticeTone.Warning, message);
    }

    private void EndChange(string message)
    {
        ReturnToOverview();
        ShowNotice(NoticeTone.Error, message);
    }

    private void HandleCountdownTick(object? sender, EventArgs e)
    {
        TimeLeftText = _countdown.DescribeTimeLeft();
        bool isTimeUp = _countdown.MeasureTimeLeft() == TimeSpan.Zero;
        if (isTimeUp && IsIdle)
        {
            EndByTime();
        }
    }

    private void EndByTime()
    {
        _logger.Info("The time to finish the second-factor change ran out.");
        AbandonPendingChange();
        string message = IsStatusKnown
            ? DescribeRestart(Strings.TwoFactorTimeUpFormat)
            : Strings.TwoFactorServerFailure;
        EndChange(message);
    }

    private void AbandonPendingChange()
    {
        if (_pendingVerification is null)
        {
            return;
        }

        Action abandonment = CreateAbandonment(_pendingVerification);
        _ = Task.Run(() => OneWayCall.RunQuietly(abandonment, nameof(AbandonPendingChange)));
    }

    private Action CreateAbandonment(PendingVerification pendingVerification)
    {
        string sessionToken = _session.Token;
        if (IsEnabling)
        {
            Action abandonEnabling = () => _twoFactor.AbandonEnablingTwoFactor(sessionToken, pendingVerification);
            return abandonEnabling;
        }

        Action abandonDisabling = () => _twoFactor.AbandonDisablingTwoFactor(sessionToken, pendingVerification);
        return abandonDisabling;
    }
}
