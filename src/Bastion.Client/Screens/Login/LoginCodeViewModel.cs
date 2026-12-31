using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.Login;
using Bastion.Client.Networking.Channels;
using Bastion.Domain.Accounts;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.Login;

public sealed class LoginCodeViewModel : ViewModel, IDisposable
{
    private const int CountdownTickSeconds = 1;
    private const string TimeLeftFormat = @"m\:ss";

    private static readonly TimeSpan _countdownTick = TimeSpan.FromSeconds(CountdownTickSeconds);
    private static readonly ILog _logger = LogManager.GetLogger(typeof(LoginCodeViewModel));

    private readonly PendingVerification _pendingVerification;
    private readonly string _identifier;
    private readonly ILanguageService _languages;
    private readonly IAccountClient _accounts;
    private readonly INavigator _navigator;
    private readonly TimeProvider _timeProvider;
    private readonly SynchronizationContext? _uiContext;
    private readonly ITimer _countdownTimer;
    private readonly long _startedAt;
    private bool _isCountingDown = true;
    private bool _canHaveEmailCode;

    public LoginCodeViewModel(
        PendingVerification pendingVerification,
        string identifier,
        ILanguageService languages,
        IAccountClient accounts,
        INavigator navigator,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(pendingVerification);
        ArgumentNullException.ThrowIfNull(identifier);
        ArgumentNullException.ThrowIfNull(languages);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(navigator);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _pendingVerification = pendingVerification;
        _identifier = identifier;
        _languages = languages;
        _accounts = accounts;
        _navigator = navigator;
        _timeProvider = timeProvider;
        _uiContext = SynchronizationContext.Current;
        Code = string.Empty;
        NoticeTitle = string.Empty;
        NoticeMessage = string.Empty;
        _startedAt = timeProvider.GetTimestamp();
        TimeLeftText = DescribeTimeLeft(VerificationCodePolicy.TwoFactorValidity);
        _countdownTimer = timeProvider.CreateTimer(HandleCountdownTick, state: null, _countdownTick, _countdownTick);
    }

    public string TimeLeftText
    {
        get => Get<string>();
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

    [DependsOn(nameof(HasEnded))]
    public bool IsInProgress
    {
        get
        {
            bool isInProgress = !HasEnded;
            return isInProgress;
        }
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
            UpdateTimeLeft();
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
            UpdateTimeLeft();
        }
    }

    public void UseAuthenticator()
    {
        if (!CanVerify)
        {
            return;
        }

        CodeSource = TwoFactorCodeSource.Authenticator;
        ResetCode();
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

    public void Dispose()
    {
        StopCountdown();
        _countdownTimer.Dispose();
    }

    private static string DescribeTimeLeft(TimeSpan timeLeft)
    {
        double roundedUpSeconds = Math.Ceiling(timeLeft.TotalSeconds);
        var shownTime = TimeSpan.FromSeconds(roundedUpSeconds);
        string timeText = shownTime.ToString(TimeLeftFormat, CultureInfo.InvariantCulture);
        return string.Format(CultureInfo.CurrentCulture, Strings.LoginCodeTimeLeftFormat, timeText);
    }

    private void HandleCountdownTick(object? state)
    {
        UiThread.Run(_uiContext, UpdateTimeLeft);
    }

    private void UpdateTimeLeft()
    {
        if (!_isCountingDown)
        {
            return;
        }

        TimeSpan timeLeft = MeasureTimeLeft();
        if (timeLeft > TimeSpan.Zero)
        {
            TimeLeftText = DescribeTimeLeft(timeLeft);
            return;
        }

        TimeLeftText = DescribeTimeLeft(TimeSpan.Zero);
        if (IsIdle)
        {
            EndByTime();
        }
    }

    private TimeSpan MeasureTimeLeft()
    {
        TimeSpan elapsedTime = _timeProvider.GetElapsedTime(_startedAt);
        TimeSpan timeLeft = VerificationCodePolicy.TwoFactorValidity - elapsedTime;
        return timeLeft;
    }

    private void EndByTime()
    {
        _logger.Info("The time to enter the second-factor code ran out.");
        EndVerification(Strings.LoginCodeTimeUp);
        _ = Task.Run(AbandonLogIn);
    }

    private void StopCountdown()
    {
        _isCountingDown = false;
        _countdownTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    private void ResetCode()
    {
        Code = string.Empty;
        IsCodeMissing = false;
        IsCodeMalformed = false;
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
            EndInvalidVerification();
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
        try
        {
            await Task.Run(SendLoginEmailCode);
        }
        catch (ConnectionLostException)
        {
            _canHaveEmailCode = true;
            throw;
        }

        ShowEmailCodeSent();
    }

    private void SendLoginEmailCode()
    {
        _accounts.SendLoginEmailCode(_pendingVerification);
    }

    private void ShowEmailCodeSent()
    {
        bool isAnotherCode = IsEmailCode;
        _canHaveEmailCode = true;
        CodeSource = TwoFactorCodeSource.Email;
        ResetCode();
        if (isAnotherCode)
        {
            ShowNotice(NoticeTone.Success, Strings.VerificationResent);
        }
    }

    private void ShowEmailCodeNotSent(EmailCodeNotSentException notSent)
    {
        if (TwoFactorCodeEntry.CanReturnToEmail(CodeSource, _canHaveEmailCode, notSent))
        {
            CodeSource = TwoFactorCodeSource.Email;
            ResetCode();
        }

        ShowNotice(NoticeTone.Warning, TwoFactorCodeEntry.DescribeNotSent(notSent));
    }

    private void EnterMainMenu(LoggedInSession session)
    {
        StopCountdown();
        _languages.ShowAccountLanguage(session.PreferredLanguage);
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
                EndVerification(Strings.LoginCodeAttemptsExhausted);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported login rejection.");
        }
    }

    private void ShowRejectedCode(string message)
    {
        ResetCode();
        ShowNotice(NoticeTone.Warning, message);
    }

    private void EndInvalidVerification()
    {
        TimeSpan timeLeft = MeasureTimeLeft();
        string message = timeLeft > _countdownTick
            ? Strings.LoginCodeVerificationEnded
            : Strings.LoginCodeTimeUp;
        EndVerification(message);
    }

    private void EndRestrictedVerification(AccountRestrictedException rejection)
    {
        if (rejection.Restriction == AccountRestriction.Banned)
        {
            EndSanctionedVerification(Strings.SanctionBannedTitle, Strings.SanctionBannedMessage);
            return;
        }

        if (rejection.Restriction == AccountRestriction.Suspended)
        {
            EndSuspendedVerification(rejection.SuspendedUntil);
            return;
        }

        string lockedMessage = AccountLockText.DescribeWait(rejection.LockMinutes);
        EndVerification(lockedMessage);
    }

    private void EndSuspendedVerification(DateTime? suspendedUntil)
    {
        if (suspendedUntil is null)
        {
            EndVerification(Strings.LoginAccountSanctioned);
            return;
        }

        string message = SuspensionText.DescribeEnd(suspendedUntil.Value, _timeProvider);
        EndSanctionedVerification(Strings.SanctionSuspendedTitle, message);
    }

    private void EndSanctionedVerification(string title, string message)
    {
        EndVerification(message);
        NoticeTitle = title;
    }

    private void EndVerification(string message)
    {
        StopCountdown();
        HasEnded = true;
        ResetCode();
        ShowNotice(NoticeTone.Error, message);
    }

    private void AbandonLogIn()
    {
        Action abandonLogIn = () => _accounts.AbandonLogIn(_pendingVerification);
        OneWayCall.RunQuietly(abandonLogIn, nameof(IAccountClient.AbandonLogIn));
    }
}
