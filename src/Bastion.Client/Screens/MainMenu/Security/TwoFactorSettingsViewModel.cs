using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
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
    private PendingVerification? _pendingVerification;

    public TwoFactorSettingsViewModel(LoggedInSession session, ITwoFactorClient twoFactor)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(twoFactor);

        _session = session;
        _twoFactor = twoFactor;
        Password = string.Empty;
        AuthenticatorCode = string.Empty;
        SetupUri = string.Empty;
        ManualEntryKeyText = string.Empty;
        NoticeMessage = string.Empty;
    }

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

    public bool IsEnabling
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(Step))]
    [DependsOn(nameof(IsEnabling))]
    public bool ShowsQrCode => IsCodeStep && IsEnabling;

    [DependsOn(nameof(IsTwoFactorEnabled))]
    public string StatusTextKey
    {
        get
        {
            string textKey = IsTwoFactorEnabled ? nameof(Strings.TwoFactorStatusOn) : nameof(Strings.TwoFactorStatusOff);
            return textKey;
        }
    }

    [DependsOn(nameof(IsTwoFactorEnabled))]
    public string ChangeButtonTextKey
    {
        get
        {
            string textKey = IsTwoFactorEnabled
                ? nameof(Strings.TwoFactorDisableButton)
                : nameof(Strings.TwoFactorEnableButton);
            return textKey;
        }
    }

    [DependsOn(nameof(IsEnabling))]
    public string CodeHintTextKey
    {
        get
        {
            string textKey = IsEnabling ? nameof(Strings.TwoFactorScanHint) : nameof(Strings.TwoFactorDisableHint);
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
        }
    }

    public bool IsPasswordMissing
    {
        get => Get<bool>();
        private set => Set(value);
    }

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
        Func<Task> loadStatus = LoadStatus;
        await RunStep(loadStatus);
    }

    public void BeginChange()
    {
        if (IsBusy || Step != TwoFactorSettingsStep.Overview)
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
            return;
        }

        string password = Password;
        Password = string.Empty;
        Func<Task> sendPassword = () => SendPassword(password);
        await RunStep(sendPassword);
    }

    public async Task ConfirmCode()
    {
        if (IsBusy || _pendingVerification is not PendingVerification pendingVerification)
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

        Func<Task> sendCode = () => SendCode(pendingVerification, code);
        await RunStep(sendCode);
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
        if (IsBusy)
        {
            return;
        }

        CloseDialog();
    }

    public void Dispose()
    {
        CloseDialog();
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
        Password = string.Empty;
        AuthenticatorCode = string.Empty;
        SetupUri = string.Empty;
        ManualEntryKeyText = string.Empty;
        Step = TwoFactorSettingsStep.Overview;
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
            ShowRejection(ex.Rejection, ex.RemainingAttempts);
        }
        catch (InvalidVerificationException ex)
        {
            _logger.Warn("The verification of the second-factor change is no longer valid.", ex);
            EndChange(Strings.TwoFactorVerificationExpired);
        }
        catch (AccountRestrictedException ex)
        {
            _logger.Warn($"The account was locked during the second-factor change. Restriction={ex.Restriction}", ex);
            string lockedMessage = FormatWithCurrentCulture(Strings.TwoFactorAccountLockedFormat, ex.LockMinutes);
            EndChange(lockedMessage);
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The session ended during the second-factor change.", ex);
            EndChange(Strings.TwoFactorSessionEnded);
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
        }
    }

    private void ClearNotice()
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

    private async Task LoadStatus()
    {
        string sessionToken = _session.Token;
        IsTwoFactorEnabled = await Task.Run(() => _twoFactor.IsTwoFactorEnabled(sessionToken));
    }

    private async Task SendPassword(string password)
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
        AuthenticatorCode = string.Empty;
        Step = TwoFactorSettingsStep.Code;
    }

    private async Task SendCode(PendingVerification pendingVerification, string code)
    {
        string sessionToken = _session.Token;
        if (IsEnabling)
        {
            await Task.Run(() => _twoFactor.CompleteEnablingTwoFactor(sessionToken, pendingVerification, code));
        }
        else
        {
            await Task.Run(() => _twoFactor.CompleteDisablingTwoFactor(sessionToken, pendingVerification, code));
        }

        FinishChange();
    }

    private void FinishChange()
    {
        IsTwoFactorEnabled = IsEnabling;
        string message = IsEnabling ? Strings.TwoFactorEnabledNotice : Strings.TwoFactorDisabledNotice;
        ReturnToOverview();
        ShowNotice(NoticeTone.Success, message);
    }

    private void ShowRejection(TwoFactorRejection rejection, int remainingAttempts)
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
                ShowRejectedCode(Strings.TwoFactorWrongCodeFormat, remainingAttempts);
                break;
            case TwoFactorRejection.CodeAlreadyUsed:
                ShowRejectedCode(Strings.TwoFactorCodeAlreadyUsedFormat, remainingAttempts);
                break;
            case TwoFactorRejection.AttemptsExhausted:
                EndChange(Strings.TwoFactorAttemptsExhausted);
                break;
            case TwoFactorRejection.GuestAccount:
                EndChange(Strings.RegisteredAccountsOnly);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported second-factor rejection.");
        }
    }

    private void ShowAlreadyChanged(bool isTwoFactorEnabled)
    {
        IsTwoFactorEnabled = isTwoFactorEnabled;
        ReturnToOverview();
        ShowNotice(NoticeTone.Warning, Strings.TwoFactorAlreadyChanged);
    }

    private void ShowRejectedCode(string messageFormat, int remainingAttempts)
    {
        AuthenticatorCode = string.Empty;
        string message = FormatWithCurrentCulture(messageFormat, remainingAttempts);
        ShowNotice(NoticeTone.Warning, message);
    }

    private void EndChange(string message)
    {
        ReturnToOverview();
        ShowNotice(NoticeTone.Error, message);
    }

    private void AbandonPendingChange()
    {
        if (_pendingVerification is not PendingVerification pendingVerification)
        {
            return;
        }

        Action abandonment = CreateAbandonment(pendingVerification);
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
