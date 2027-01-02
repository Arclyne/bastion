using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.Settings;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Sessions;
using Bastion.Domain.Accounts;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Settings;

public sealed class PasswordChangeViewModel : ViewModel
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(PasswordChangeViewModel));

    private readonly LoggedInSession _session;
    private readonly IAccountSettingsClient _accountSettings;

    public PasswordChangeViewModel(LoggedInSession session, IAccountSettingsClient accountSettings)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(accountSettings);

        _session = session;
        _accountSettings = accountSettings;
        CurrentPassword = string.Empty;
        NewPassword = string.Empty;
        NewPasswordConfirmation = string.Empty;
        NoticeMessage = string.Empty;
    }

    public event EventHandler<PasswordChangedEventArgs>? PasswordChanged;

    public event EventHandler? OutcomeLost;

    public event EventHandler? SessionEnded;

    public event EventHandler? AccountLocked;

    public bool IsOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string CurrentPassword
    {
        get => Get<string>();
        set
        {
            if (value is null || !Set(value))
            {
                return;
            }

            IsCurrentPasswordMissing = false;
            ClearNotice();
        }
    }

    public bool IsCurrentPasswordMissing
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string NewPassword
    {
        get => Get<string>();
        set
        {
            if (value is null || !Set(value))
            {
                return;
            }

            IsNewPasswordRejected = false;
            IsConfirmationMismatched = false;
            ClearNotice();
        }
    }

    public bool IsNewPasswordRejected
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(NewPassword))]
    public bool IsNewPasswordLongEnough => IsNewPasswordFreeOf(PasswordShortfalls.TooShort);

    [DependsOn(nameof(NewPassword))]
    public bool IsNewPasswordVariedEnough => IsNewPasswordFreeOf(PasswordShortfalls.TooFewCharacterGroups);

    [DependsOn(nameof(NewPassword))]
    public bool IsNewPasswordFreeOfNickname => IsNewPasswordFreeOf(PasswordShortfalls.ContainsNickname);

    public string NewPasswordConfirmation
    {
        get => Get<string>();
        set
        {
            if (value is null || !Set(value))
            {
                return;
            }

            IsConfirmationMismatched = false;
            ClearNotice();
        }
    }

    public bool IsConfirmationMismatched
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
    public string SaveButtonTextKey
    {
        get
        {
            string textKey = IsBusy
                ? nameof(Strings.PasswordChangeSaveButtonBusy)
                : nameof(Strings.PasswordChangeSaveButton);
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

    public string NoticeMessage
    {
        get => Get<string>();
        private set => Set(value);
    }

    public void Open()
    {
        if (IsOpen)
        {
            return;
        }

        ClearForm();
        IsOpen = true;
    }

    public void Cancel()
    {
        if (IsBusy)
        {
            return;
        }

        CloseDialog();
    }

    public async Task Save()
    {
        if (IsBusy || !IsOpen)
        {
            return;
        }

        ClearNotice();
        if (!IsFormValid())
        {
            return;
        }

        string currentPassword = CurrentPassword;
        string newPassword = NewPassword;
        IsBusy = true;
        try
        {
            string sessionToken = _session.Token;
            int closedSessionCount = await Task.Run(
                () => _accountSettings.ChangePassword(sessionToken, currentPassword, newPassword));
            FinishChange(closedSessionCount);
        }
        catch (PasswordChangeRejectedException ex)
        {
            _logger.Warn($"The server turned down the password change. Rejection={ex.Rejection}", ex);
            ShowRejection(ex.Rejection);
        }
        catch (AccountRestrictedException ex)
        {
            _logger.Warn($"The account was locked during the password change. Restriction={ex.Restriction}", ex);
            ShowLock(ex);
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The session ended during the password change.", ex);
            EndSession();
        }
        catch (ConnectionLostException ex)
        {
            _logger.Error("The connection was lost while the password was being changed.", ex);
            LoseOutcome();
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Error("The server could not be reached to change the password.", ex);
            ShowFailure(Strings.PasswordChangeServerFailure);
        }
        catch (ServerErrorException ex)
        {
            _logger.Error("The server failed during the password change and its outcome is unknown.", ex);
            LoseOutcome();
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void Close()
    {
        if (IsBusy)
        {
            return;
        }

        CloseDialog();
    }

    private bool IsNewPasswordFreeOf(PasswordShortfalls unwantedShortfalls)
    {
        PasswordShortfalls shortfalls = PasswordPolicy.FindShortfalls(NewPassword, _session.Nickname, string.Empty);
        PasswordShortfalls foundShortfalls = shortfalls & unwantedShortfalls;
        return foundShortfalls == PasswordShortfalls.None;
    }

    private bool IsFormValid()
    {
        IsCurrentPasswordMissing = CurrentPassword.Length == 0;
        PasswordShortfalls shortfalls = PasswordPolicy.FindShortfalls(NewPassword, _session.Nickname, string.Empty);
        IsNewPasswordRejected = shortfalls != PasswordShortfalls.None;
        IsConfirmationMismatched = !IsNewPasswordRejected && NewPassword != NewPasswordConfirmation;
        return !IsCurrentPasswordMissing && !IsNewPasswordRejected && !IsConfirmationMismatched;
    }

    private void FinishChange(int closedSessionCount)
    {
        CloseDialog();
        var passwordChangedEventArgs = new PasswordChangedEventArgs(closedSessionCount);
        PasswordChanged?.Invoke(this, passwordChangedEventArgs);
    }

    private void LoseOutcome()
    {
        CloseDialog();
        OutcomeLost?.Invoke(this, EventArgs.Empty);
    }

    private void ShowRejection(PasswordChangeRejection rejection)
    {
        switch (rejection)
        {
            case PasswordChangeRejection.WrongPassword:
                CurrentPassword = string.Empty;
                ShowNotice(NoticeTone.Warning, Strings.PasswordChangeWrongPassword);
                break;
            case PasswordChangeRejection.SamePassword:
                ClearNewPasswords();
                ShowNotice(NoticeTone.Warning, Strings.PasswordChangeSamePassword);
                break;
            case PasswordChangeRejection.PolicyNotMet:
                ClearNewPasswords();
                ShowNotice(NoticeTone.Warning, Strings.PasswordChangePolicyNotMet);
                break;
            case PasswordChangeRejection.GuestAccount:
                ShowFailure(Strings.PasswordChangeGuestAccount);
                break;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(rejection),
                    rejection,
                    "Unsupported password-change rejection.");
        }
    }

    private void ShowFailure(string message)
    {
        ClearPasswords();
        ShowNotice(NoticeTone.Error, message);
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
        ShowFailure(lockedMessage);
    }

    private void EndSession()
    {
        CloseDialog();
        SessionEnded?.Invoke(this, EventArgs.Empty);
    }

    private void CloseDialog()
    {
        ClearForm();
        IsOpen = false;
    }

    private void ClearForm()
    {
        ClearPasswords();
        IsCurrentPasswordMissing = false;
        IsNewPasswordRejected = false;
        IsConfirmationMismatched = false;
        ClearNotice();
    }

    private void ClearPasswords()
    {
        CurrentPassword = string.Empty;
        ClearNewPasswords();
    }

    private void ClearNewPasswords()
    {
        NewPassword = string.Empty;
        NewPasswordConfirmation = string.Empty;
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
}
