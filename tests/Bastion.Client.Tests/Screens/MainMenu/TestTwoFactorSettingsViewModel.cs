using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.TwoFactor;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens;
using Bastion.Client.Screens.MainMenu.Security;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Accounts;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu;

public sealed class TestTwoFactorSettingsViewModel : IDisposable
{
    private const string SessionToken = "session-token";
    private const string Nickname = "marta_muros";
    private const string PreferredLanguage = "es-MX";
    private const string Password = "Secret#2026";
    private const string ValidCode = "123456";
    private const string MalformedCode = "12a456";
    private const string SpacedCode = " 123 456 ";
    private const int TwoAttemptsLeft = 2;
    private const int NoAttemptsLeft = 0;
    private const int WaitSeconds = 37;
    private const int LockMinutes = 5;
    private const int OneRead = 1;
    private const int OneRequest = 1;
    private const int CountdownTickSeconds = 1;
    private const string WholeTime = "5:00";
    private const string TimeAfterOneTick = "4:59";
    private const int NoActiveTimers = 0;
    private const int AnswerWaitSeconds = 5;

    private static readonly DateTimeOffset _openedAt = new(2026, 11, 27, 18, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan _countdownTick = TimeSpan.FromSeconds(CountdownTickSeconds);
    private static readonly TimeSpan _answerWait = TimeSpan.FromSeconds(AnswerWaitSeconds);

    private readonly FakeTwoFactorClient _twoFactor = new();
    private readonly ManualTimeProvider _timeProvider = new(_openedAt);
    private readonly TwoFactorSettingsViewModel _viewModel;
    private readonly List<string> _changedProperties = [];
    private bool _isIdleWhileSending = true;
    private bool _isCodeStepWhileSending;
    private string _buttonTextKeyWhileSending = string.Empty;
    private string _statusTextKeyWhileReading = string.Empty;
    private bool _isButtonShownWhileReading = true;
    private string _confirmTextKeyWhileBusy = string.Empty;
    private Task _secondOpening = Task.CompletedTask;
    private Task _secondRequest = Task.CompletedTask;
    private bool _isCodeStepAfterCanceling;

    public TestTwoFactorSettingsViewModel()
    {
        _viewModel = InlineUiContext.CreateViewModel(CreateViewModel);
    }

    public void Dispose()
    {
        _viewModel.Dispose();
    }

    [Fact]
    public async Task Open_SecondFactorOn_ShowsItOn()
    {
        _twoFactor.IsEnabled = true;

        await _viewModel.Open();

        Assert.True(_viewModel.IsTwoFactorEnabled);
    }

    [Fact]
    public async Task Open_GuestAccount_ShowsRegisteredAccountsOnly()
    {
        _twoFactor.StatusFailure = CreateRejection(TwoFactorRejection.GuestAccount, NoAttemptsLeft);

        await _viewModel.Open();

        Assert.Equal(Strings.RegisteredAccountsOnly, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task BeginChange_SecondFactorOff_AsksForThePassword()
    {
        await _viewModel.Open();

        _viewModel.BeginChange();

        Assert.True(_viewModel.IsPasswordStep);
    }

    [Fact]
    public async Task ConfirmPassword_EmptyPassword_MarksPasswordMissing()
    {
        await OpenAndBeginChange();

        await _viewModel.ConfirmPassword();

        Assert.True(_viewModel.IsPasswordMissing);
    }

    [Fact]
    public async Task ConfirmPassword_EmptyAfterAWrongPassword_ClearsTheNotice()
    {
        await OpenAndBeginChange();
        _twoFactor.PasswordFailure = CreateRejection(TwoFactorRejection.WrongPassword, NoAttemptsLeft);
        _viewModel.Password = Password;
        await _viewModel.ConfirmPassword();

        await _viewModel.ConfirmPassword();

        Assert.False(_viewModel.HasStepNotice);
    }

    [Fact]
    public async Task ConfirmPassword_TurningOn_ShowsTheQrCode()
    {
        await OpenAndBeginChange();
        _viewModel.Password = Password;

        await _viewModel.ConfirmPassword();

        Assert.True(_viewModel.ShowsQrCode);
    }

    [Fact]
    public async Task ConfirmPassword_TurningOn_KeepsTheSetupUri()
    {
        await OpenAndBeginChange();
        _viewModel.Password = Password;

        await _viewModel.ConfirmPassword();

        Assert.Equal(FakeTwoFactorClient.SetupUri, _viewModel.SetupUri);
    }

    [Fact]
    public async Task ConfirmPassword_TurningOff_AsksForTheCodeWithoutQrCode()
    {
        _twoFactor.IsEnabled = true;
        await OpenAndBeginChange();
        _viewModel.Password = Password;

        await _viewModel.ConfirmPassword();

        Assert.False(_viewModel.ShowsQrCode);
    }

    [Fact]
    public async Task ConfirmPassword_AlreadyOffElsewhere_SkipsTheCode()
    {
        _twoFactor.IsEnabled = true;
        await OpenAndBeginChange();
        _twoFactor.PasswordFailure = CreateRejection(TwoFactorRejection.AlreadyDisabled, NoAttemptsLeft);
        _viewModel.Password = Password;

        await _viewModel.ConfirmPassword();

        Assert.True(_viewModel.IsOverviewStep);
    }

    [Fact]
    public async Task ConfirmCode_TurningOn_TurnsItOn()
    {
        await ReachCodeStep();
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.True(_viewModel.IsTwoFactorEnabled);
    }

    [Fact]
    public async Task ConfirmCode_WrongCode_StaysOnTheCode()
    {
        await ReachCodeStep();
        _twoFactor.CodeFailure = CreateRejection(TwoFactorRejection.WrongCode, TwoAttemptsLeft);
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.True(_viewModel.IsCodeStep);
    }

    [Fact]
    public async Task ConfirmCode_MalformedCode_MarksCodeMalformed()
    {
        await ReachCodeStep();
        _viewModel.Code = MalformedCode;

        await _viewModel.ConfirmCode();

        Assert.True(_viewModel.IsCodeMalformed);
    }

    [Fact]
    public async Task ConfirmCode_EmptyAfterAWrongCode_ClearsTheNotice()
    {
        await ReachCodeStep();
        _twoFactor.CodeFailure = CreateRejection(TwoFactorRejection.WrongCode, TwoAttemptsLeft);
        _viewModel.Code = ValidCode;
        await _viewModel.ConfirmCode();

        await _viewModel.ConfirmCode();

        Assert.False(_viewModel.HasStepNotice);
    }

    [Fact]
    public async Task Dispose_CodeStep_DropsTheSetupUri()
    {
        await ReachCodeStep();

        _viewModel.Dispose();

        Assert.Empty(_viewModel.SetupUri);
    }

    [Fact]
    public async Task Cancel_CodeStep_ReturnsToOverview()
    {
        await ReachCodeStep();

        _viewModel.Cancel();

        Assert.True(_viewModel.IsOverviewStep);
    }

    [Fact]
    public async Task Close_OpenDialog_ClosesIt()
    {
        await _viewModel.Open();

        _viewModel.Close();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Open_Overview_KeepsTheDialogClosed()
    {
        await _viewModel.Open();

        Assert.False(_viewModel.IsDialogOpen);
    }

    [Fact]
    public async Task BeginChange_SecondFactorOff_OpensTheDialog()
    {
        await _viewModel.Open();

        _viewModel.BeginChange();

        Assert.True(_viewModel.IsDialogOpen);
    }

    [Fact]
    public async Task ConfirmCode_TurningOn_ShowsTheNoticeOutsideTheDialog()
    {
        await ReachCodeStep();
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.True(_viewModel.HasOverviewNotice);
    }

    [Fact]
    public async Task OffersEmailCode_TurningOffCodeStep_IsTrue()
    {
        await ReachDisablingCodeStep();

        bool isEmailCodeOffered = _viewModel.OffersEmailCode;

        Assert.True(isEmailCodeOffered);
    }

    [Fact]
    public async Task ConfirmPassword_LockStarted_RaisesAccountLocked()
    {
        RestrictPassword(AccountRestriction.TooManyAttempts);
        bool isAccountLocked = false;
        _viewModel.AccountLocked += (_, _) => isAccountLocked = true;
        await OpenAndBeginChange();
        _viewModel.Password = Password;

        await _viewModel.ConfirmPassword();

        Assert.True(isAccountLocked);
    }

    [Fact]
    public async Task ConfirmPassword_LockStarted_ClosesTheDialog()
    {
        RestrictPassword(AccountRestriction.TooManyAttempts);
        await OpenAndBeginChange();
        _viewModel.Password = Password;

        await _viewModel.ConfirmPassword();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task ConfirmPassword_AccountAlreadyLocked_StaysOpen()
    {
        RestrictPassword(AccountRestriction.Locked);
        await OpenAndBeginChange();
        _viewModel.Password = Password;

        await _viewModel.ConfirmPassword();

        Assert.True(_viewModel.IsOpen);
    }

    [Fact]
    public async Task ConfirmPassword_AccountAlreadyLocked_SaysForHowLong()
    {
        RestrictPassword(AccountRestriction.Locked);
        await OpenAndBeginChange();
        _viewModel.Password = Password;
        string expectedMessage = string.Format(
            CultureInfo.CurrentCulture,
            Strings.TwoFactorAccountLockedFormat,
            LockMinutes);

        await _viewModel.ConfirmPassword();

        Assert.Equal(expectedMessage, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ConfirmCode_VerificationNoLongerValid_AsksToTryAgain()
    {
        await ReachCodeStep();
        _twoFactor.CodeFailure = new InvalidVerificationException(new InvalidOperationException());
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(Strings.TwoFactorChangeFailed, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ConfirmCode_AnswerLostAfterTurningOn_SaysItIsOn()
    {
        await ReachCodeStep();
        _twoFactor.CodeFailure = new ConnectionLostException();
        _twoFactor.IsEnabled = true;
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(Strings.TwoFactorEnabledNotice, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ConfirmCode_AnswerLostAfterTurningOff_SaysItIsOff()
    {
        await ReachDisablingCodeStep();
        _twoFactor.CodeFailure = new ConnectionLostException();
        _twoFactor.IsEnabled = false;
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(Strings.TwoFactorDisabledNotice, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ConfirmCode_AnswerLostWithoutChange_AsksToTryAgain()
    {
        await ReachCodeStep();
        _twoFactor.CodeFailure = new ConnectionLostException();
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(Strings.TwoFactorChangeFailed, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ConfirmCode_AnswerLostWithoutChange_ReturnsToTheOverview()
    {
        await ReachCodeStep();
        _twoFactor.CodeFailure = new ConnectionLostException();
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.True(_viewModel.IsOverviewStep);
    }

    [Fact]
    public async Task ConfirmCode_AnswerLostAndStatusUnreachable_ReturnsToTheOverview()
    {
        await ReachCodeStep();
        _twoFactor.CodeFailure = new ConnectionLostException();
        _twoFactor.StatusFailure = new ServerUnreachableException();
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.True(_viewModel.IsOverviewStep);
    }

    [Fact]
    public async Task ConfirmCode_AnswerLostAndStatusUnreachable_ShowsAnError()
    {
        await ReachCodeStep();
        _twoFactor.CodeFailure = new ConnectionLostException();
        _twoFactor.StatusFailure = new ServerUnreachableException();
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(Strings.TwoFactorServerFailure, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Password_TypedAfterAWrongOne_ClearsTheNotice()
    {
        await OpenAndBeginChange();
        _twoFactor.PasswordFailure = CreateRejection(TwoFactorRejection.WrongPassword, NoAttemptsLeft);
        _viewModel.Password = Password;
        await _viewModel.ConfirmPassword();

        _viewModel.Password = Password;

        Assert.False(_viewModel.HasStepNotice);
    }

    [Fact]
    public async Task ConfirmPassword_WrongPassword_KeepsTheNoticeOnTheEmptyField()
    {
        await OpenAndBeginChange();
        _twoFactor.PasswordFailure = CreateRejection(TwoFactorRejection.WrongPassword, NoAttemptsLeft);
        _viewModel.Password = Password;

        await _viewModel.ConfirmPassword();

        Assert.Equal(Strings.TwoFactorWrongPassword, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Cancel_AfterAWrongPassword_ClearsTheNotice()
    {
        _twoFactor.PasswordFailure = CreateRejection(TwoFactorRejection.WrongPassword, TwoAttemptsLeft);
        await ReachCodeStep();

        _viewModel.Cancel();

        Assert.False(_viewModel.HasOverviewNotice);
    }

    [Fact]
    public async Task ConfirmPassword_ClosedBeforeTheAnswer_DropsTheSetupUri()
    {
        _twoFactor.WhileCheckingPassword = _viewModel.Dispose;

        await ReachCodeStep();

        Assert.Empty(_viewModel.SetupUri);
    }

    [Fact]
    public async Task ConfirmPassword_ClosedBeforeTheAnswer_DoesNotReachTheCode()
    {
        _twoFactor.IsEnabled = true;
        _twoFactor.WhileCheckingPassword = _viewModel.Dispose;

        await ReachCodeStep();

        Assert.False(_viewModel.IsCodeStep);
    }

    [Fact]
    public async Task Code_TypedAfterAWrongOne_ClearsTheNotice()
    {
        await ReachCodeStep();
        _twoFactor.CodeFailure = CreateRejection(TwoFactorRejection.WrongCode, TwoAttemptsLeft);
        _viewModel.Code = ValidCode;
        await _viewModel.ConfirmCode();

        _viewModel.Code = ValidCode;

        Assert.False(_viewModel.HasStepNotice);
    }

    [Fact]
    public async Task BeginChange_AfterCancelingWithoutPassword_IsNotMarked()
    {
        await OpenAndBeginChange();
        await _viewModel.ConfirmPassword();
        _viewModel.Cancel();

        _viewModel.BeginChange();

        Assert.False(_viewModel.IsPasswordMissing);
    }

    [Fact]
    public async Task ConfirmPassword_AfterCancelingWithoutCode_DoesNotMarkTheCode()
    {
        await ReachCodeStep();
        await _viewModel.ConfirmCode();
        _viewModel.Cancel();
        _viewModel.BeginChange();
        _viewModel.Password = Password;

        await _viewModel.ConfirmPassword();

        Assert.False(_viewModel.HasCodeError);
    }

    [Fact]
    public async Task SendEmailCode_CodeMarkedAsMissing_RemovesTheMark()
    {
        await ReachDisablingCodeStep();
        await _viewModel.ConfirmCode();

        await _viewModel.SendEmailCode();

        Assert.False(_viewModel.HasCodeError);
    }

    [Fact]
    public async Task UseAuthenticator_EmailCodeMarkedAsMissing_RemovesTheMark()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();
        await _viewModel.ConfirmCode();

        _viewModel.UseAuthenticator();

        Assert.False(_viewModel.HasCodeError);
    }

    [Fact]
    public async Task Close_WhileReadingTheStatus_ClosesSettings()
    {
        _twoFactor.WhileReadingStatus = _viewModel.Close;

        await _viewModel.Open();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Close_WhileChecking_KeepsTheStep()
    {
        await ReachDisablingCodeStep();
        _twoFactor.WhileSendingEmailCode = _viewModel.Close;

        await _viewModel.SendEmailCode();

        Assert.True(_viewModel.IsCodeStep);
    }

    [Fact]
    public async Task Open_ReopenedWhileReadingTheStatus_ReadsItOnce()
    {
        _twoFactor.WhileReadingStatus = ReopenOnce;

        await _viewModel.Open();
        await _secondOpening;

        Assert.Equal(OneRead, _twoFactor.StatusReadCount);
    }

    [Fact]
    public async Task ConfirmPassword_SessionEnded_RaisesSessionEnded()
    {
        bool hasSessionEnded = false;
        _viewModel.SessionEnded += (_, _) => hasSessionEnded = true;
        await OpenAndBeginChange();
        _twoFactor.PasswordFailure = new InvalidSessionException();
        _viewModel.Password = Password;

        await _viewModel.ConfirmPassword();

        Assert.True(hasSessionEnded);
    }

    [Fact]
    public async Task ConfirmPassword_SessionEnded_ClosesTheDialog()
    {
        await OpenAndBeginChange();
        _twoFactor.PasswordFailure = new InvalidSessionException();
        _viewModel.Password = Password;

        await _viewModel.ConfirmPassword();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task StatusTextKey_StatusNotRead_SaysItIsUnknown()
    {
        _twoFactor.StatusFailure = new ServerUnreachableException();

        await _viewModel.Open();

        Assert.Equal(nameof(Strings.TwoFactorStatusUnknown), _viewModel.StatusTextKey);
    }

    [Fact]
    public async Task StatusTextKey_WhileReadingTheStatus_SaysItIsBeingChecked()
    {
        _twoFactor.WhileReadingStatus = RecordStatusText;

        await _viewModel.Open();

        Assert.Equal(nameof(Strings.TwoFactorStatusLoading), _statusTextKeyWhileReading);
    }

    [Theory]
    [InlineData(true, nameof(Strings.TwoFactorStatusOn))]
    [InlineData(false, nameof(Strings.TwoFactorStatusOff))]
    public async Task StatusTextKey_StatusRead_SaysHowItIs(bool isEnabled, string expectedTextKey)
    {
        _twoFactor.IsEnabled = isEnabled;

        await _viewModel.Open();

        Assert.Equal(expectedTextKey, _viewModel.StatusTextKey);
    }

    [Fact]
    public async Task ChangeButtonTextKey_StatusNotRead_OffersToRetry()
    {
        _twoFactor.StatusFailure = new ServerUnreachableException();

        await _viewModel.Open();

        Assert.Equal(nameof(Strings.CommonRetryButton), _viewModel.ChangeButtonTextKey);
    }

    [Fact]
    public async Task ShowsChangeButton_ReadingTheStatus_HidesIt()
    {
        _twoFactor.WhileReadingStatus = RecordTheButton;

        await _viewModel.Open();

        Assert.False(_isButtonShownWhileReading);
    }

    [Fact]
    public async Task ShowsChangeButton_StatusNotRead_ShowsIt()
    {
        _twoFactor.StatusFailure = new ServerUnreachableException();

        await _viewModel.Open();

        Assert.True(_viewModel.ShowsChangeButton);
    }

    [Fact]
    public async Task BeginChange_StatusNotRead_StaysInTheOverview()
    {
        _twoFactor.StatusFailure = new ServerUnreachableException();
        await _viewModel.Open();

        _viewModel.BeginChange();

        Assert.True(_viewModel.IsOverviewStep);
    }

    [Fact]
    public async Task RetryStatus_ServerIsBack_ShowsTheStatus()
    {
        _twoFactor.IsEnabled = true;
        _twoFactor.StatusFailure = new ServerUnreachableException();
        await _viewModel.Open();
        _twoFactor.StatusFailure = null;

        await _viewModel.RetryStatus();

        Assert.Equal(nameof(Strings.TwoFactorStatusOn), _viewModel.StatusTextKey);
    }

    [Fact]
    public async Task RetryStatus_ServerIsBack_RemovesTheNotice()
    {
        _twoFactor.StatusFailure = new ServerUnreachableException();
        await _viewModel.Open();
        _twoFactor.StatusFailure = null;

        await _viewModel.RetryStatus();

        Assert.False(_viewModel.HasOverviewNotice);
    }

    [Fact]
    public async Task RetryStatus_StatusKnown_ReadsNothing()
    {
        await _viewModel.Open();

        await _viewModel.RetryStatus();

        Assert.Equal(OneRead, _twoFactor.StatusReadCount);
    }

    [Fact]
    public async Task ConfirmCode_AnswerLostAndStatusUnreachable_SaysTheStatusIsUnknown()
    {
        await ReachCodeStep();
        _twoFactor.CodeFailure = new ConnectionLostException();
        _twoFactor.StatusFailure = new ServerUnreachableException();
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(nameof(Strings.TwoFactorStatusUnknown), _viewModel.StatusTextKey);
    }

    [Fact]
    public async Task ConfirmCode_ServerErrorAfterTurningOn_SaysItIsOn()
    {
        await ReachCodeStep();
        _twoFactor.CodeFailure = new ServerErrorException();
        _twoFactor.IsEnabled = true;
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(Strings.TwoFactorEnabledNotice, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ConfirmCode_ServerErrorWithoutChange_AsksToTryAgain()
    {
        await ReachCodeStep();
        _twoFactor.CodeFailure = new ServerErrorException();
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(Strings.TwoFactorServerFailure, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ConfirmCode_AcceptedAfterAnUnreachableStatus_KnowsTheStatus()
    {
        await ReachCodeStep();
        await FailCodeAndStatus();
        _twoFactor.CodeFailure = null;
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(nameof(Strings.TwoFactorStatusOn), _viewModel.StatusTextKey);
    }

    [Fact]
    public async Task ConfirmCode_OwnChangeFoundAfterAnUnreachableStatus_SaysItIsOn()
    {
        await ReachCodeStep();
        await FailCodeAndStatus();
        _twoFactor.CodeFailure = new InvalidVerificationException(new InvalidOperationException());
        _twoFactor.StatusFailure = null;
        _twoFactor.IsEnabled = true;
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(Strings.TwoFactorEnabledNotice, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ConfirmCode_EndedStepTurnedOnElsewhere_ShowsItOn()
    {
        await ReachCodeStep();
        _twoFactor.CodeFailure = new InvalidVerificationException(new InvalidOperationException());
        _twoFactor.IsEnabled = true;
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(nameof(Strings.TwoFactorStatusOn), _viewModel.StatusTextKey);
    }

    [Fact]
    public async Task ConfirmCode_EndedStepTurnedOnElsewhere_NamesTheOtherDevice()
    {
        await ReachCodeStep();
        _twoFactor.CodeFailure = new InvalidVerificationException(new InvalidOperationException());
        _twoFactor.IsEnabled = true;
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(Strings.TwoFactorAlreadyChanged, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task SendEmailCode_EndedStepTurnedOffElsewhere_ShowsItOff()
    {
        await ReachDisablingCodeStep();
        _twoFactor.EmailCodeFailure = new InvalidVerificationException(new InvalidOperationException());
        _twoFactor.IsEnabled = false;

        await _viewModel.SendEmailCode();

        Assert.Equal(nameof(Strings.TwoFactorStatusOff), _viewModel.StatusTextKey);
    }

    [Fact]
    public async Task SendEmailCode_EndedStepTurnedOffElsewhere_NamesTheOtherDevice()
    {
        await ReachDisablingCodeStep();
        _twoFactor.EmailCodeFailure = new InvalidVerificationException(new InvalidOperationException());
        _twoFactor.IsEnabled = false;

        await _viewModel.SendEmailCode();

        Assert.Equal(Strings.TwoFactorAlreadyChanged, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ConfirmCode_ServerErrorWithoutChange_StaysOnTheCode()
    {
        await ReachCodeStep();
        _twoFactor.CodeFailure = new ServerErrorException();
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.True(_viewModel.IsCodeStep);
    }

    [Fact]
    public async Task TimeLeftText_CodeStep_ShowsTheWholeTime()
    {
        await ReachCodeStep();

        Assert.Equal(FormatTimeLeft(WholeTime), _viewModel.TimeLeftText);
    }

    [Fact]
    public async Task TimeLeftText_OneTickLater_ShowsLessTime()
    {
        await ReachCodeStep();

        _timeProvider.Advance(_countdownTick);

        Assert.Equal(FormatTimeLeft(TimeAfterOneTick), _viewModel.TimeLeftText);
    }

    [Fact]
    public async Task TimeLeftText_SecondChange_StartsAgain()
    {
        await ReachCodeStep();
        _timeProvider.Advance(_countdownTick);
        _viewModel.Cancel();
        _viewModel.BeginChange();
        _viewModel.Password = Password;

        await _viewModel.ConfirmPassword();

        Assert.Equal(FormatTimeLeft(WholeTime), _viewModel.TimeLeftText);
    }

    [Fact]
    public async Task IsOverviewStep_TimeUp_TurnsTrue()
    {
        await ReachCodeStep();

        RunOutOfTime();

        Assert.True(_viewModel.IsOverviewStep);
    }

    [Fact]
    public async Task NoticeMessage_TimeUp_SaysHowToStartAgain()
    {
        await ReachCodeStep();

        RunOutOfTime();

        Assert.Equal(FormatTimeUp(Strings.TwoFactorEnableButton), _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ConfirmCode_StepEndedInTheLastSecond_SaysTheTimeIsUp()
    {
        await ReachCodeStep();
        _timeProvider.Advance(VerificationCodePolicy.TwoFactorValidity - _countdownTick);
        _twoFactor.CodeFailure = new InvalidVerificationException(new InvalidOperationException());
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(FormatTimeUp(Strings.TwoFactorEnableButton), _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task IsOverviewStep_TimeUp_TellsTheServer()
    {
        await ReachCodeStep();

        RunOutOfTime();

        await _twoFactor.EnablingAbandoned.WaitAsync(_answerWait);
        Assert.True(_twoFactor.EnablingAbandoned.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task SendEmailCode_TimeUpWhileSending_SaysTheTimeIsUp()
    {
        await ReachDisablingCodeStep();
        _twoFactor.WhileSendingEmailCode = RunOutOfTime;

        await _viewModel.SendEmailCode();

        Assert.Equal(FormatTimeUp(Strings.TwoFactorDisableButton), _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task SendEmailCode_TimeUpWhileSending_KeepsTheStepOpenUntilTheAnswer()
    {
        await ReachDisablingCodeStep();
        _twoFactor.WhileSendingEmailCode = RunOutOfTimeWhileSending;

        await _viewModel.SendEmailCode();

        Assert.True(_isCodeStepWhileSending);
    }

    [Fact]
    public async Task NoticeMessage_TimeUpWithoutKnowingTheStatus_SaysSomethingWentWrong()
    {
        await ReachCodeStep();
        await FailCodeAndStatus();

        RunOutOfTime();

        Assert.Equal(Strings.TwoFactorServerFailure, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ConfirmPassword_LongWaitBeforeThePassword_StartsWithTheWholeTime()
    {
        await OpenAndBeginChange();
        RunOutOfTime();
        _viewModel.Password = Password;

        await _viewModel.ConfirmPassword();

        Assert.Equal(FormatTimeLeft(WholeTime), _viewModel.TimeLeftText);
    }

    [Fact]
    public async Task Cancel_TurningOnCodeStep_TellsTheServer()
    {
        await ReachCodeStep();

        _viewModel.Cancel();

        await _twoFactor.EnablingAbandoned.WaitAsync(_answerWait);
        Assert.True(_twoFactor.EnablingAbandoned.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task Cancel_TurningOffCodeStep_TellsTheServer()
    {
        await ReachDisablingCodeStep();

        _viewModel.Cancel();

        await _twoFactor.DisablingAbandoned.WaitAsync(_answerWait);
        Assert.True(_twoFactor.DisablingAbandoned.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task Cancel_WhileCheckingTheCode_KeepsTheStep()
    {
        await ReachCodeStep();
        _twoFactor.WhileCheckingCode = CancelAndRecordTheStep;
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.True(_isCodeStepAfterCanceling);
    }

    [Fact]
    public async Task ConfirmPassword_WhileCheckingThePassword_SendsItOnce()
    {
        await OpenAndBeginChange();
        _twoFactor.WhileCheckingPassword = SendThePasswordAgain;
        _viewModel.Password = Password;

        await _viewModel.ConfirmPassword();
        await _secondRequest;

        Assert.Equal(OneRequest, _twoFactor.PasswordCheckCount);
    }

    [Fact]
    public async Task ConfirmCode_WhileCheckingTheCode_SendsItOnce()
    {
        await ReachCodeStep();
        _twoFactor.WhileCheckingCode = SendTheCodeAgain;
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();
        await _secondRequest;

        Assert.Equal(OneRequest, _twoFactor.CodeCheckCount);
    }

    [Fact]
    public async Task ConfirmCode_CodeWithSpaces_TurnsTheSecondFactorOn()
    {
        await ReachCodeStep();
        _viewModel.Code = SpacedCode;

        await _viewModel.ConfirmCode();

        Assert.True(_viewModel.IsTwoFactorEnabled);
    }

    [Fact]
    public async Task UseAuthenticator_WhileCheckingTheEmailCode_KeepsTheEmail()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();
        _twoFactor.WhileCheckingCode = _viewModel.UseAuthenticator;
        _twoFactor.CodeFailure = new ServerUnreachableException();
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(TwoFactorCodeSource.Email, _viewModel.CodeSource);
    }

    [Fact]
    public async Task SendEmailCode_FirstEmail_ShowsNoNotice()
    {
        await ReachDisablingCodeStep();

        await _viewModel.SendEmailCode();

        Assert.False(_viewModel.HasStepNotice);
    }

    [Fact]
    public async Task Cancel_CodeStep_StopsTheCountdown()
    {
        await ReachCodeStep();

        _viewModel.Cancel();

        Assert.Equal(NoActiveTimers, _timeProvider.CountActiveTimers());
    }

    [Fact]
    public async Task ConfirmCode_AcceptedCode_StopsTheCountdown()
    {
        await ReachCodeStep();
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(NoActiveTimers, _timeProvider.CountActiveTimers());
    }

    [Fact]
    public async Task Dispose_CodeStep_ReleasesTheTimer()
    {
        await ReachCodeStep();

        _viewModel.Dispose();

        Assert.False(_timeProvider.HasUndisposedTimers());
    }

    [Theory]
    [InlineData(false, nameof(Strings.TwoFactorEnableExplanation))]
    [InlineData(true, nameof(Strings.TwoFactorDisableExplanation))]
    public async Task ExplanationTextKey_EachChange_SaysWhatItDoes(bool isEnabled, string expectedTextKey)
    {
        _twoFactor.IsEnabled = isEnabled;

        await OpenAndBeginChange();

        Assert.Equal(expectedTextKey, _viewModel.ExplanationTextKey);
    }

    [Fact]
    public async Task ExplanationTextKey_ChangeBegins_IsAnnounced()
    {
        await _viewModel.Open();
        _viewModel.PropertyChanged += RecordChange;

        _viewModel.BeginChange();

        Assert.Contains(nameof(_viewModel.ExplanationTextKey), _changedProperties);
    }

    [Fact]
    public async Task ConfirmCodeButtonTextKey_CodeSubmitted_IsAnnounced()
    {
        await ReachCodeStep();
        _viewModel.Code = ValidCode;
        _viewModel.PropertyChanged += RecordChange;

        await _viewModel.ConfirmCode();

        Assert.Contains(nameof(_viewModel.ConfirmCodeButtonTextKey), _changedProperties);
    }

    [Fact]
    public async Task ConfirmCodeButtonTextKey_TurningOn_SaysTurnOn()
    {
        await ReachCodeStep();

        Assert.Equal(nameof(Strings.TwoFactorEnableButton), _viewModel.ConfirmCodeButtonTextKey);
    }

    [Fact]
    public async Task ConfirmCodeButtonTextKey_TurningOff_SaysTurnOff()
    {
        await ReachDisablingCodeStep();

        Assert.Equal(nameof(Strings.TwoFactorDisableButton), _viewModel.ConfirmCodeButtonTextKey);
    }

    [Fact]
    public async Task ConfirmCodeButtonTextKey_WhileCheckingTheCode_SaysItIsVerifying()
    {
        await ReachCodeStep();
        _twoFactor.WhileCheckingCode = RecordConfirmText;
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(nameof(Strings.TwoFactorVerifyButtonBusy), _confirmTextKeyWhileBusy);
    }

    [Fact]
    public async Task ConfirmCodeButtonTextKey_WhileSendingTheEmail_KeepsItsText()
    {
        await ReachDisablingCodeStep();
        _twoFactor.WhileSendingEmailCode = RecordConfirmText;

        await _viewModel.SendEmailCode();

        Assert.Equal(nameof(Strings.TwoFactorDisableButton), _confirmTextKeyWhileBusy);
    }

    [Fact]
    public async Task ConfirmCode_AppCodesExhausted_SuggestsCheckingThePhoneClock()
    {
        await ReachCodeStep();
        _twoFactor.CodeFailure = CreateRejection(TwoFactorRejection.AttemptsExhausted, NoAttemptsLeft);
        _viewModel.Code = ValidCode;
        string expectedMessage = string.Format(
            CultureInfo.CurrentCulture,
            Strings.TwoFactorAppAttemptsExhaustedFormat,
            Strings.TwoFactorEnableButton);

        await _viewModel.ConfirmCode();

        Assert.Equal(expectedMessage, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ConfirmCode_AppCodesExhaustedWithoutKnowingTheStatus_AsksToTryAgain()
    {
        await ReachCodeStep();
        await FailCodeAndStatus();
        _twoFactor.CodeFailure = CreateRejection(TwoFactorRejection.AttemptsExhausted, NoAttemptsLeft);
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(Strings.TwoFactorAttemptsExhausted, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ConfirmCode_EmailCodesExhausted_AsksToTryAgain()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();
        _twoFactor.CodeFailure = CreateRejection(TwoFactorRejection.AttemptsExhausted, NoAttemptsLeft);
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(Strings.TwoFactorAttemptsExhausted, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task OffersEmailCode_TurningOnCodeStep_IsFalse()
    {
        await ReachCodeStep();

        bool isEmailCodeOffered = _viewModel.OffersEmailCode;

        Assert.False(isEmailCodeOffered);
    }

    [Fact]
    public async Task OffersEmailCode_TurningOffPasswordStep_IsFalse()
    {
        _twoFactor.IsEnabled = true;
        await OpenAndBeginChange();

        bool isEmailCodeOffered = _viewModel.OffersEmailCode;

        Assert.False(isEmailCodeOffered);
    }

    [Fact]
    public async Task OffersAuthenticator_TurningOffWithTheApp_IsFalse()
    {
        await ReachDisablingCodeStep();

        bool isAuthenticatorOffered = _viewModel.OffersAuthenticator;

        Assert.False(isAuthenticatorOffered);
    }

    [Fact]
    public async Task EmailCodeButtonTextKey_TurningOff_OffersTheEmail()
    {
        await ReachDisablingCodeStep();

        string buttonTextKey = _viewModel.EmailCodeButtonTextKey;

        Assert.Equal(nameof(Strings.TwoFactorEmailCodeButton), buttonTextKey);
    }

    [Fact]
    public async Task CodeHintTextKey_TurningOffWithTheApp_AsksForTheAppCode()
    {
        await ReachDisablingCodeStep();

        string hintTextKey = _viewModel.CodeHintTextKey;

        Assert.Equal(nameof(Strings.TwoFactorDisableHint), hintTextKey);
    }

    [Fact]
    public async Task CodeHintTextKey_TurningOn_ShowsTheScanHint()
    {
        await ReachCodeStep();

        string hintTextKey = _viewModel.CodeHintTextKey;

        Assert.Equal(nameof(Strings.TwoFactorScanHint), hintTextKey);
    }

    [Fact]
    public async Task SendEmailCode_TurningOff_SwitchesToTheEmail()
    {
        await ReachDisablingCodeStep();

        await _viewModel.SendEmailCode();

        Assert.Equal(TwoFactorCodeSource.Email, _viewModel.CodeSource);
    }

    [Fact]
    public async Task SendEmailCode_TurningOff_ShowsTheEmailHint()
    {
        await ReachDisablingCodeStep();

        await _viewModel.SendEmailCode();

        Assert.Equal(nameof(Strings.TwoFactorDisableEmailHint), _viewModel.CodeHintTextKey);
    }

    [Fact]
    public async Task SendEmailCode_TurningOff_OffersTheApp()
    {
        await ReachDisablingCodeStep();

        await _viewModel.SendEmailCode();

        Assert.True(_viewModel.OffersAuthenticator);
    }

    [Fact]
    public async Task SendEmailCode_TurningOff_AsksForTheEmailCode()
    {
        await ReachDisablingCodeStep();

        await _viewModel.SendEmailCode();

        Assert.Equal(nameof(Strings.TwoFactorEmailCodeRequired), _viewModel.MissingCodeTextKey);
    }

    [Fact]
    public async Task SendEmailCode_TurningOn_SendsNothing()
    {
        await ReachCodeStep();

        await _viewModel.SendEmailCode();

        Assert.Equal(0, _twoFactor.EmailCodesSent);
    }

    [Fact]
    public async Task SendEmailCode_SecondCode_SaysANewCodeWasSent()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();

        await _viewModel.SendEmailCode();

        Assert.Equal(Strings.VerificationResent, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task SendEmailCode_TooSoon_ShowsTheWait()
    {
        await ReachDisablingCodeStep();
        _twoFactor.EmailCodeFailure = CreateNotSent(EmailCodeNotSentReason.TooSoon);
        string expectedMessage = string.Format(
            CultureInfo.CurrentCulture,
            Strings.VerificationResendWaitFormat,
            WaitSeconds);

        await _viewModel.SendEmailCode();

        Assert.Equal(expectedMessage, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task SendEmailCode_WhileSending_SaysItIsSending()
    {
        await ReachDisablingCodeStep();
        _twoFactor.WhileSendingEmailCode = RecordWhileSending;

        await _viewModel.SendEmailCode();

        Assert.Equal(nameof(Strings.TwoFactorEmailCodeSending), _buttonTextKeyWhileSending);
    }

    [Fact]
    public async Task SendEmailCode_WhileSending_KeepsTheDialogBusy()
    {
        await ReachDisablingCodeStep();
        _twoFactor.WhileSendingEmailCode = RecordWhileSending;

        await _viewModel.SendEmailCode();

        Assert.False(_isIdleWhileSending);
    }

    [Fact]
    public async Task SendEmailCode_DeliveryFailed_StaysWithTheApp()
    {
        await ReachDisablingCodeStep();
        _twoFactor.EmailCodeFailure = CreateNotSent(EmailCodeNotSentReason.DeliveryFailed);

        await _viewModel.SendEmailCode();

        Assert.Equal(TwoFactorCodeSource.Authenticator, _viewModel.CodeSource);
    }

    [Fact]
    public async Task SendEmailCode_SentCode_OffersAnotherCode()
    {
        await ReachDisablingCodeStep();

        await _viewModel.SendEmailCode();

        Assert.Equal(nameof(Strings.VerificationResendButton), _viewModel.EmailCodeButtonTextKey);
    }

    [Fact]
    public async Task SendEmailCode_DeliveryFailedAfterUsingTheApp_ReturnsToTheEmail()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();
        _viewModel.UseAuthenticator();
        _twoFactor.EmailCodeFailure = CreateNotSent(EmailCodeNotSentReason.DeliveryFailed);

        await _viewModel.SendEmailCode();

        Assert.Equal(TwoFactorCodeSource.Email, _viewModel.CodeSource);
    }

    [Fact]
    public async Task SendEmailCode_DeliveryFailedAfterASentCode_SaysTheEarlierCodeWorks()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();
        _twoFactor.EmailCodeFailure = CreateNotSent(EmailCodeNotSentReason.DeliveryFailed);

        await _viewModel.SendEmailCode();

        Assert.Equal(Strings.TwoFactorEmailCodeNotResent, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task SendEmailCode_DeliveryFailedAfterALostAnswer_AsksToTryAgain()
    {
        await ReachDisablingCodeStep();
        _twoFactor.EmailCodeFailure = new ConnectionLostException(new InvalidOperationException());
        await _viewModel.SendEmailCode();
        _twoFactor.EmailCodeFailure = CreateNotSent(EmailCodeNotSentReason.DeliveryFailed);

        await _viewModel.SendEmailCode();

        Assert.Equal(Strings.VerificationResendFailed, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task SendEmailCode_DeliveryFailedAfterALostResend_AsksToTryAgain()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();
        _twoFactor.EmailCodeFailure = new ConnectionLostException(new InvalidOperationException());
        await _viewModel.SendEmailCode();
        _twoFactor.EmailCodeFailure = CreateNotSent(EmailCodeNotSentReason.DeliveryFailed);

        await _viewModel.SendEmailCode();

        Assert.Equal(Strings.VerificationResendFailed, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task SendEmailCode_DeliveryFailedInAnotherChange_AsksToTryAgain()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();
        _viewModel.Cancel();
        _viewModel.BeginChange();
        _viewModel.Password = Password;
        await _viewModel.ConfirmPassword();
        _twoFactor.EmailCodeFailure = CreateNotSent(EmailCodeNotSentReason.DeliveryFailed);

        await _viewModel.SendEmailCode();

        Assert.Equal(Strings.VerificationResendFailed, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task SendEmailCode_DeliveryFailed_OffersTheEmailAgain()
    {
        await ReachDisablingCodeStep();
        _twoFactor.EmailCodeFailure = CreateNotSent(EmailCodeNotSentReason.DeliveryFailed);

        await _viewModel.SendEmailCode();

        Assert.Equal(nameof(Strings.TwoFactorEmailCodeButton), _viewModel.EmailCodeButtonTextKey);
    }

    [Fact]
    public async Task SendEmailCode_PasswordStep_SendsNothing()
    {
        _twoFactor.IsEnabled = true;
        await OpenAndBeginChange();

        await _viewModel.SendEmailCode();

        Assert.Equal(0, _twoFactor.EmailCodesSent);
    }

    [Fact]
    public async Task SendEmailCode_TooSoonAfterUsingTheApp_ReturnsToTheEmail()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();
        _viewModel.UseAuthenticator();
        _twoFactor.EmailCodeFailure = CreateNotSent(EmailCodeNotSentReason.TooSoon);

        await _viewModel.SendEmailCode();

        Assert.Equal(TwoFactorCodeSource.Email, _viewModel.CodeSource);
    }

    [Fact]
    public async Task SendEmailCode_TooSoonWithoutAnEarlierCode_StaysWithTheApp()
    {
        await ReachDisablingCodeStep();
        _twoFactor.EmailCodeFailure = CreateNotSent(EmailCodeNotSentReason.TooSoon);

        await _viewModel.SendEmailCode();

        Assert.Equal(TwoFactorCodeSource.Authenticator, _viewModel.CodeSource);
    }

    [Fact]
    public async Task SendEmailCode_TooSoonAfterALostAnswer_SwitchesToTheEmail()
    {
        await ReachDisablingCodeStep();
        _twoFactor.EmailCodeFailure = new ConnectionLostException(new InvalidOperationException());
        await _viewModel.SendEmailCode();
        _twoFactor.EmailCodeFailure = CreateNotSent(EmailCodeNotSentReason.TooSoon);

        await _viewModel.SendEmailCode();

        Assert.Equal(TwoFactorCodeSource.Email, _viewModel.CodeSource);
    }

    [Fact]
    public async Task SendEmailCode_TooSoonAfterAnUnreachableServer_StaysWithTheApp()
    {
        await ReachDisablingCodeStep();
        _twoFactor.EmailCodeFailure = new ServerUnreachableException(new InvalidOperationException());
        await _viewModel.SendEmailCode();
        _twoFactor.EmailCodeFailure = CreateNotSent(EmailCodeNotSentReason.TooSoon);

        await _viewModel.SendEmailCode();

        Assert.Equal(TwoFactorCodeSource.Authenticator, _viewModel.CodeSource);
    }

    [Fact]
    public async Task SendEmailCode_TooSoonInANewChange_StaysWithTheApp()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();
        _viewModel.Cancel();
        _viewModel.BeginChange();
        _viewModel.Password = Password;
        await _viewModel.ConfirmPassword();
        _twoFactor.EmailCodeFailure = CreateNotSent(EmailCodeNotSentReason.TooSoon);

        await _viewModel.SendEmailCode();

        Assert.Equal(TwoFactorCodeSource.Authenticator, _viewModel.CodeSource);
    }

    [Fact]
    public async Task ConfirmCode_EmailCode_TurnsItOffByEmail()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.True(_twoFactor.WasDisabledByEmail);
    }

    [Fact]
    public async Task ConfirmCode_EmailCode_ShowsItOff()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.False(_viewModel.IsTwoFactorEnabled);
    }

    [Fact]
    public async Task ConfirmCode_AppCode_TurnsItOffWithTheApp()
    {
        await ReachDisablingCodeStep();
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.False(_twoFactor.WasDisabledByEmail);
    }

    [Fact]
    public async Task ConfirmCode_WrongEmailCode_ShowsTheEmailWarning()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();
        _twoFactor.CodeFailure = CreateRejection(TwoFactorRejection.WrongCode, TwoAttemptsLeft);
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.Equal(Strings.TwoFactorEmailCodeWrong, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ConfirmCode_MalformedEmailCode_MarksCodeMalformed()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();
        _viewModel.Code = MalformedCode;

        await _viewModel.ConfirmCode();

        Assert.True(_viewModel.IsCodeMalformed);
    }

    [Fact]
    public async Task UseAuthenticator_EmailCode_ReturnsToTheApp()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();

        _viewModel.UseAuthenticator();

        Assert.Equal(TwoFactorCodeSource.Authenticator, _viewModel.CodeSource);
    }

    [Fact]
    public async Task UseAuthenticator_EmailCode_ClearsTheCode()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();
        _viewModel.Code = ValidCode;

        _viewModel.UseAuthenticator();

        Assert.Empty(_viewModel.Code);
    }

    [Fact]
    public async Task UseAuthenticator_EmailCode_ClearsTheNotice()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();
        await _viewModel.SendEmailCode();

        _viewModel.UseAuthenticator();

        Assert.Equal(NoticeTone.None, _viewModel.NoticeTone);
    }

    [Fact]
    public async Task ConfirmCode_AppCodeAfterTheEmail_TurnsItOffWithTheApp()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();
        _viewModel.UseAuthenticator();
        _viewModel.Code = ValidCode;

        await _viewModel.ConfirmCode();

        Assert.False(_twoFactor.WasDisabledByEmail);
    }

    [Fact]
    public async Task Cancel_EmailCode_StartsTheNextChangeWithTheApp()
    {
        await ReachDisablingCodeStep();
        await _viewModel.SendEmailCode();

        _viewModel.Cancel();

        Assert.Equal(TwoFactorCodeSource.Authenticator, _viewModel.CodeSource);
    }

    private void RestrictPassword(AccountRestriction restriction)
    {
        var cause = new InvalidOperationException();
        _twoFactor.PasswordFailure = new AccountRestrictedException(restriction, LockMinutes, cause);
    }

    private void RecordWhileSending()
    {
        _isIdleWhileSending = _viewModel.IsIdle;
        _buttonTextKeyWhileSending = _viewModel.EmailCodeButtonTextKey;
    }

    private async Task ReachDisablingCodeStep()
    {
        _twoFactor.IsEnabled = true;
        await ReachCodeStep();
    }

    private static EmailCodeNotSentException CreateNotSent(EmailCodeNotSentReason reason)
    {
        var cause = new InvalidOperationException();
        var retryDelay = TimeSpan.FromSeconds(WaitSeconds);
        return new EmailCodeNotSentException(reason, retryDelay, cause);
    }

    private TwoFactorSettingsViewModel CreateViewModel()
    {
        var session = new LoggedInSession(SessionToken, Nickname, PreferredLanguage);
        return new TwoFactorSettingsViewModel(session, _twoFactor, _timeProvider);
    }

    private void RunOutOfTime()
    {
        _timeProvider.Advance(VerificationCodePolicy.TwoFactorValidity);
    }

    private void RunOutOfTimeWhileSending()
    {
        RunOutOfTime();
        _isCodeStepWhileSending = _viewModel.IsCodeStep;
    }

    private void CancelAndRecordTheStep()
    {
        _viewModel.Cancel();
        _isCodeStepAfterCanceling = _viewModel.IsCodeStep;
    }

    private void SendThePasswordAgain()
    {
        _twoFactor.WhileCheckingPassword = null;
        _viewModel.Password = Password;
        _secondRequest = _viewModel.ConfirmPassword();
    }

    private void SendTheCodeAgain()
    {
        _twoFactor.WhileCheckingCode = null;
        _secondRequest = _viewModel.ConfirmCode();
    }

    private static string FormatTimeUp(string buttonText)
    {
        return string.Format(CultureInfo.CurrentCulture, Strings.TwoFactorTimeUpFormat, buttonText);
    }

    private static string FormatTimeLeft(string timeLeft)
    {
        return string.Format(CultureInfo.CurrentCulture, Strings.LoginCodeTimeLeftFormat, timeLeft);
    }

    private void RecordChange(object? sender, PropertyChangedEventArgs e)
    {
        _changedProperties.Add(e.PropertyName ?? string.Empty);
    }

    private void RecordConfirmText()
    {
        _confirmTextKeyWhileBusy = _viewModel.ConfirmCodeButtonTextKey;
    }

    private void RecordStatusText()
    {
        _statusTextKeyWhileReading = _viewModel.StatusTextKey;
    }

    private void ReopenOnce()
    {
        _twoFactor.WhileReadingStatus = null;
        _viewModel.Close();
        _secondOpening = _viewModel.Open();
    }

    private async Task OpenAndBeginChange()
    {
        await _viewModel.Open();
        _viewModel.BeginChange();
    }

    private void RecordTheButton()
    {
        _isButtonShownWhileReading = _viewModel.ShowsChangeButton;
    }

    private async Task FailCodeAndStatus()
    {
        _twoFactor.CodeFailure = new ServerErrorException();
        _twoFactor.StatusFailure = new ServerUnreachableException();
        _viewModel.Code = ValidCode;
        await _viewModel.ConfirmCode();
    }

    private async Task ReachCodeStep()
    {
        await OpenAndBeginChange();
        _viewModel.Password = Password;
        await _viewModel.ConfirmPassword();
    }

    private static TwoFactorRejectedException CreateRejection(TwoFactorRejection rejection, int remainingAttempts)
    {
        var cause = new InvalidOperationException();
        return new TwoFactorRejectedException(rejection, remainingAttempts, cause);
    }
}
