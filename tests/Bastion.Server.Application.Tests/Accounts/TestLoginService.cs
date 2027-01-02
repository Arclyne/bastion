using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Moderation;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.Login;
using Bastion.Server.Application.Accounts.Passwords;
using Bastion.Server.Application.Accounts.TwoFactor;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Mail;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Application.Tests.Accounts;

public sealed class TestLoginService
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";
    private const string Password = "Secret#2026";
    private const string WrongPassword = "Wrong#1";
    private const string OtherPassword = "Other#2026";
    private const string UnknownIdentifier = "nobody";
    private const int FailuresThatLock = 3;
    private const int WrongCodesThatLock = 9;
    private const int WrongCodesInAStep = 3;
    private const int FirstLockMinutes = 5;
    private const int OneSimulatedCheck = 1;
    private const int GuestNumber = 4821;
    private const string GuestFriendCode = "GST4K2";
    private const byte OneFailure = 1;
    private const byte NoFailures = 0;
    private const int CountAndSuspensionSaves = 2;
    private const int CheckAndSessionLocks = 2;
    private const int CheckCodeAndSessionTransactions = 3;
    private const int OneSave = 1;
    private const string WrongCode = "000000";
    private const int SuspendingStrike = 2;
    private const int BanningStrike = 3;
    private const long EarlierTimeStep = FakeTwoFactorProvider.ValidCodeTimeStep - 10;
    private const string EmailCode = FakeVerificationCodeGenerator.Code;

    private static readonly DateTime _now = new(2026, 10, 15, 12, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new("10.0.0.7", "device-1", "1.0.0");
    private static readonly ClientConnection _outdatedConnection = new("10.0.0.7", "device-1", "0.1.0");
    private static readonly byte[] _salt = [9];
    private static readonly byte[] _tokenHashOfAnotherDevice = [4, 5, 6];

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakePasswordHasher _passwordHasher = new();
    private readonly LoginService _loginService;
    private readonly List<int> _lockCountsWhenSaving = [];
    private int _lockCount;
    private int _saveCountWhenLocking;

    public TestLoginService()
    {
        var tokenGenerator = new FakeSessionTokenGenerator();
        var twoFactorProvider = new FakeTwoFactorProvider();
        var codeGenerator = new FakeVerificationCodeGenerator();
        IVerificationEmailSender emailSender = Substitute.For<IVerificationEmailSender>();
        ISessionChannelCloser sessionChannelCloser = Substitute.For<ISessionChannelCloser>();
        var twoFactorVerifier = new TwoFactorVerifier(
            _unitOfWork,
            tokenGenerator,
            twoFactorProvider,
            codeGenerator,
            emailSender,
            new ConcurrentChangeRetry(_unitOfWork),
            sessionChannelCloser);
        var passwordVerifier = new PasswordVerifier(_unitOfWork, _passwordHasher, sessionChannelCloser);
        _loginService = new LoginService(
            _unitOfWork,
            _passwordHasher,
            passwordVerifier,
            tokenGenerator,
            twoFactorVerifier);
    }

    [Fact]
    public void LogIn_UnknownIdentifier_ThrowsInvalidCredentialsException()
    {
        AccessAttempt attempt = CreateAttempt(UnknownIdentifier);

        Action logIn = () => _loginService.LogIn(attempt, Password);

        Assert.Throws<InvalidCredentialsException>(logIn);
    }

    [Fact]
    public void LogIn_OutdatedClient_SaysWhichVersionItNeeds()
    {
        AddActiveAccount(Nickname);
        var attempt = new AccessAttempt(Nickname, _outdatedConnection, _now);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        Exception? exception = Record.Exception(logIn);

        var rejection = exception as OutdatedClientException;
        Assert.Equal(ClientVersionPolicy.MinimumVersion, rejection?.MinimumVersion);
    }

    [Fact]
    public void LogIn_OutdatedClientWithUnknownIdentifier_ThrowsOutdatedClientException()
    {
        var attempt = new AccessAttempt(UnknownIdentifier, _outdatedConnection, _now);

        Action logIn = () => _loginService.LogIn(attempt, Password);

        Assert.Throws<OutdatedClientException>(logIn);
    }

    [Fact]
    public void LogIn_OutdatedClientWithWrongPassword_DoesNotCountTheFailure()
    {
        Account account = AddActiveAccount(Nickname);
        var attempt = new AccessAttempt(Nickname, _outdatedConnection, _now);
        Action logIn = () => _loginService.LogIn(attempt, WrongPassword);

        _ = Record.Exception(logIn);

        Assert.Equal(NoFailures, account.FailedLoginCount);
    }

    [Fact]
    public void LogIn_OutdatedClient_RecordsClientOutdated()
    {
        AddActiveAccount(Nickname);

        LogInWithAnOutdatedClient();

        AccessLog accessLog = Assert.Single(_unitOfWork.AccessLogRepository.AccessLogs);
        Assert.Equal(AccessLogResult.ClientOutdated, accessLog.Result);
    }

    [Fact]
    public void LogIn_OutdatedClient_RecordsTheEnteredIdentifier()
    {
        AddActiveAccount(Nickname);

        LogInWithAnOutdatedClient();

        AccessLog accessLog = Assert.Single(_unitOfWork.AccessLogRepository.AccessLogs);
        Assert.Equal(Nickname, accessLog.EnteredIdentifier);
    }

    [Fact]
    public void LogIn_OutdatedClient_DoesNotRecordTheAccount()
    {
        AddActiveAccount(Nickname);

        LogInWithAnOutdatedClient();

        AccessLog accessLog = Assert.Single(_unitOfWork.AccessLogRepository.AccessLogs);
        Assert.Null(accessLog.AccountId);
    }

    [Fact]
    public void LogIn_OutdatedClient_SavesTheRecord()
    {
        LogInWithAnOutdatedClient();

        Assert.Equal(OneSave, _unitOfWork.SaveCount);
    }

    [Fact]
    public void LogIn_UnknownIdentifier_SimulatesAPasswordCheck()
    {
        AccessAttempt attempt = CreateAttempt(UnknownIdentifier);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        _ = Record.Exception(logIn);

        Assert.Equal(OneSimulatedCheck, _passwordHasher.SimulatedCheckCount);
    }

    [Fact]
    public void LogIn_UnknownIdentifier_RecordsAccountNotFound()
    {
        AccessAttempt attempt = CreateAttempt(UnknownIdentifier);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        _ = Record.Exception(logIn);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.AccountNotFound, accessLog.Result);
    }

    [Fact]
    public void LogIn_GuestNickname_RecordsNoAccount()
    {
        var guest = Account.CreateGuest(GuestNumber, GuestFriendCode, _now);
        _unitOfWork.AccountRepository.AddAccount(guest);
        AccessAttempt attempt = CreateAttempt(guest.Nickname);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        _ = Record.Exception(logIn);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Null(accessLog.AccountId);
    }

    [Fact]
    public void LogIn_DeletedAccount_ThrowsInvalidCredentialsException()
    {
        AddDeletedAccount();
        AccessAttempt attempt = CreateAttempt(Nickname);

        Action logIn = () => _loginService.LogIn(attempt, Password);

        Assert.Throws<InvalidCredentialsException>(logIn);
    }

    [Fact]
    public void LogIn_DeletedAccount_RecordsAccountNotFound()
    {
        AddDeletedAccount();
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        _ = Record.Exception(logIn);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.AccountNotFound, accessLog.Result);
    }

    [Fact]
    public void LogIn_WrongPassword_ThrowsInvalidCredentialsException()
    {
        AddActiveAccount(Nickname);
        AccessAttempt attempt = CreateAttempt(Nickname);

        Action logIn = () => _loginService.LogIn(attempt, WrongPassword);

        Assert.Throws<InvalidCredentialsException>(logIn);
    }

    [Fact]
    public void LogIn_WrongPassword_CountsTheFailure()
    {
        Account account = AddActiveAccount(Nickname);
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, WrongPassword);

        _ = Record.Exception(logIn);

        Assert.Equal(OneFailure, account.FailedLoginCount);
    }

    [Fact]
    public void LogIn_ThirdWrongPassword_ThrowsAccountLockedForFiveMinutes()
    {
        AddActiveAccount(Nickname);
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, WrongPassword);
        _ = Record.Exception(logIn);
        _ = Record.Exception(logIn);

        Exception? exception = Record.Exception(logIn);

        var rejection = exception as AccountRestrictedException;
        Assert.Equal(FirstLockMinutes, rejection?.LockMinutes);
    }

    [Fact]
    public void LogIn_ThirdWrongPassword_SaysTooManyAttempts()
    {
        AddActiveAccount(Nickname);
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, WrongPassword);
        _ = Record.Exception(logIn);
        _ = Record.Exception(logIn);

        Exception? exception = Record.Exception(logIn);

        var rejection = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.TooManyAttempts, rejection?.Restriction);
    }

    [Fact]
    public void LogIn_LockedAccountWithWrongPassword_ThrowsAccountLocked()
    {
        Account account = AddActiveAccount(Nickname);
        LockAccount(account);
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, WrongPassword);

        Exception? exception = Record.Exception(logIn);

        var rejection = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.Locked, rejection?.Restriction);
    }

    [Fact]
    public void LogIn_LockedAccountWithRightPassword_ThrowsAccountLocked()
    {
        Account account = AddActiveAccount(Nickname);
        LockAccount(account);
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        Exception? exception = Record.Exception(logIn);

        var rejection = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.Locked, rejection?.Restriction);
    }

    [Fact]
    public void LogIn_LockedAccountWithWrongPassword_DoesNotExtendTheLock()
    {
        Account account = AddActiveAccount(Nickname);
        LockAccount(account);
        DateTime? expectedLockEnd = account.LockedUntil;
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, WrongPassword);

        _ = Record.Exception(logIn);

        Assert.Equal(expectedLockEnd, account.LockedUntil);
    }

    [Fact]
    public void LogIn_LockedMeanwhile_OpensNoSession()
    {
        AddActiveAccount(Nickname);
        _unitOfWork.AccountRepository.ChangeWhileWaiting = LockAccount;
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        _ = Record.Exception(logIn);

        Assert.Empty(_unitOfWork.SessionRepository.Sessions);
    }

    [Fact]
    public void LogIn_PendingAccount_ThrowsAccountPending()
    {
        AddPendingAccount(Nickname);
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        Exception? exception = Record.Exception(logIn);

        var rejection = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.Pending, rejection?.Restriction);
    }

    [Fact]
    public void LogIn_PendingAccount_RecordsAccountPending()
    {
        AddPendingAccount(Nickname);
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        _ = Record.Exception(logIn);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.AccountPending, accessLog.Result);
    }

    [Fact]
    public void LogIn_ValidCredentials_ReturnsTheSessionToken()
    {
        AddActiveAccount(Nickname);
        AccessAttempt attempt = CreateAttempt(Nickname);

        LoggedInPlayer player = _loginService.LogIn(attempt, Password);

        Assert.Equal(FakeSessionTokenGenerator.Token, player.SessionToken);
    }

    [Fact]
    public void LogIn_ValidCredentials_DoesNotMarkThePlayerAsGuest()
    {
        AddActiveAccount(Nickname);
        AccessAttempt attempt = CreateAttempt(Nickname);

        LoggedInPlayer player = _loginService.LogIn(attempt, Password);

        Assert.False(player.IsGuest);
    }

    [Fact]
    public void LogIn_ValidEmail_ReturnsThePlayerNickname()
    {
        AddActiveAccount(Nickname);
        AccessAttempt attempt = CreateAttempt(Email);

        LoggedInPlayer player = _loginService.LogIn(attempt, Password);

        Assert.Equal(Nickname, player.Nickname);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public void LogIn_EnglishOrSpanishNickname_ReturnsSameNickname(string nickname)
    {
        AddActiveAccount(nickname);
        AccessAttempt attempt = CreateAttempt(nickname);

        LoggedInPlayer player = _loginService.LogIn(attempt, Password);

        Assert.Equal(nickname, player.Nickname);
    }

    [Fact]
    public void LogIn_ValidCredentials_OpensASessionThatExpiresInADay()
    {
        AddActiveAccount(Nickname);
        AccessAttempt attempt = CreateAttempt(Nickname);
        DateTime expectedExpiry = _now.AddHours(Session.MaximumLifetimeHours);

        _loginService.LogIn(attempt, Password);

        Session session = _unitOfWork.SessionRepository.Sessions[0];
        Assert.Equal(expectedExpiry, session.ExpiresAt);
    }

    [Fact]
    public void LogIn_ValidCredentials_KeepsOnlyTheTokenHash()
    {
        AddActiveAccount(Nickname);
        AccessAttempt attempt = CreateAttempt(Nickname);
        byte[] expectedHash = new FakeSessionTokenGenerator().Hash(FakeSessionTokenGenerator.Token);

        _loginService.LogIn(attempt, Password);

        Session session = _unitOfWork.SessionRepository.Sessions[0];
        Assert.Equal(expectedHash, session.TokenHash);
    }

    [Fact]
    public void LogIn_ValidCredentials_StartsTheSessionAtTheAttemptTime()
    {
        AddActiveAccount(Nickname);
        AccessAttempt attempt = CreateAttempt(Nickname);

        _loginService.LogIn(attempt, Password);

        Session session = _unitOfWork.SessionRepository.Sessions[0];
        Assert.Equal(_now, session.StartedAt);
    }

    [Fact]
    public void LogIn_ValidCredentials_RecordsTheAddressOfTheConnection()
    {
        AddActiveAccount(Nickname);
        AccessAttempt attempt = CreateAttempt(Nickname);

        _loginService.LogIn(attempt, Password);

        Session session = _unitOfWork.SessionRepository.Sessions[0];
        Assert.Equal(_connection.IpAddress, session.IpAddress);
    }

    [Fact]
    public void LogIn_ValidCredentialsAfterAFailure_ResetsFailedLoginCount()
    {
        Account account = AddActiveAccount(Nickname);
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logInWithWrongPassword = () => _loginService.LogIn(attempt, WrongPassword);
        _ = Record.Exception(logInWithWrongPassword);

        _loginService.LogIn(attempt, Password);

        Assert.Equal(NoFailures, account.FailedLoginCount);
    }

    [Fact]
    public void LogIn_ValidCredentials_ChecksThePasswordAndOpensTheSessionInTwoTransactions()
    {
        AddActiveAccount(Nickname);
        AccessAttempt attempt = CreateAttempt(Nickname);

        _loginService.LogIn(attempt, Password);

        Assert.Equal(CheckAndSessionLocks, _unitOfWork.CompletedTransactionCount);
    }

    [Fact]
    public void LogIn_PasswordChangedAfterTheCheck_AsksForAnotherCheck()
    {
        AddActiveAccount(Nickname);
        _unitOfWork.AccountRepository.ChangeWhileWaiting = ReplacePasswordAfterTheCheck;
        AccessAttempt attempt = CreateAttempt(Nickname);

        Action logIn = () => _loginService.LogIn(attempt, Password);

        Assert.Throws<ConcurrentChangeException>(logIn);
    }

    [Fact]
    public void LogIn_PasswordChangedAfterTheCheck_OpensNoSession()
    {
        AddActiveAccount(Nickname);
        _unitOfWork.AccountRepository.ChangeWhileWaiting = ReplacePasswordAfterTheCheck;
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        _ = Record.Exception(logIn);

        Assert.Empty(_unitOfWork.SessionRepository.Sessions);
    }

    [Fact]
    public void LogIn_SecondFactorTurnedOnAfterTheCheck_AsksForAnotherCheck()
    {
        AddActiveAccount(Nickname);
        _unitOfWork.AccountRepository.ChangeWhileWaiting = TurnOnTwoFactorAfterTheCheck;
        AccessAttempt attempt = CreateAttempt(Nickname);

        Action logIn = () => _loginService.LogIn(attempt, Password);

        Assert.Throws<ConcurrentChangeException>(logIn);
    }

    [Fact]
    public void LogIn_SecondFactorTurnedOnAfterTheCheck_OpensNoSession()
    {
        AddActiveAccount(Nickname);
        _unitOfWork.AccountRepository.ChangeWhileWaiting = TurnOnTwoFactorAfterTheCheck;
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        _ = Record.Exception(logIn);

        Assert.Empty(_unitOfWork.SessionRepository.Sessions);
    }

    [Fact]
    public void LogIn_SecondFactorTurnedOnAfterTheCheck_AsksForTheCodeOnTheRetry()
    {
        AddActiveAccount(Nickname);
        _unitOfWork.AccountRepository.ChangeWhileWaiting = TurnOnTwoFactorAfterTheCheck;
        AccessAttempt attempt = CreateAttempt(Nickname);
        var changeRetry = new ConcurrentChangeRetry(_unitOfWork);
        Func<LoggedInPlayer> logIn = () => _loginService.LogIn(attempt, Password);

        Action logInWithRetry = () => changeRetry.Run(logIn);

        Assert.Throws<TwoFactorRequiredException>(logInWithRetry);
    }

    [Fact]
    public void LogIn_LockedAfterTheCheck_OpensNoSession()
    {
        AddActiveAccount(Nickname);
        _unitOfWork.AccountRepository.ChangeWhileWaiting = LockAccountAfterTheCheck;
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        _ = Record.Exception(logIn);

        Assert.Empty(_unitOfWork.SessionRepository.Sessions);
    }

    [Fact]
    public void LogIn_SuspendedAfterTheCheck_OpensNoSession()
    {
        AddActiveAccount(Nickname);
        _unitOfWork.AccountRepository.ChangeWhileWaiting = SuspendAccountAfterTheCheck;
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        _ = Record.Exception(logIn);

        Assert.Empty(_unitOfWork.SessionRepository.Sessions);
    }

    [Fact]
    public void LogIn_ValidCredentials_RecordsLoginSucceeded()
    {
        AddActiveAccount(Nickname);
        AccessAttempt attempt = CreateAttempt(Nickname);

        _loginService.LogIn(attempt, Password);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.LoginSucceeded, accessLog.Result);
    }

    [Fact]
    public void LogIn_TwoFactorAccount_ThrowsTwoFactorRequiredException()
    {
        AddTwoFactorAccount();
        AccessAttempt attempt = CreateAttempt(Nickname);

        Action logIn = () => _loginService.LogIn(attempt, Password);

        Assert.Throws<TwoFactorRequiredException>(logIn);
    }

    [Fact]
    public void LogIn_TwoFactorAccount_HandsOutTheVerificationToken()
    {
        AddTwoFactorAccount();
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        Exception? exception = Record.Exception(logIn);

        var requirement = exception as TwoFactorRequiredException;
        Assert.Equal(FakeSessionTokenGenerator.Token, requirement?.PendingVerification.VerificationToken);
    }

    [Fact]
    public void LogIn_TwoFactorAccount_OpensNoSession()
    {
        AddTwoFactorAccount();

        StartVerification();

        Assert.Empty(_unitOfWork.SessionRepository.Sessions);
    }

    [Fact]
    public void LogIn_TwoFactorAccountWithAFailure_KeepsTheFailure()
    {
        Account account = AddTwoFactorAccount();
        account.RecordFailedLogin(_now);

        StartVerification();

        Assert.Equal(OneFailure, account.FailedLoginCount);
    }

    [Fact]
    public void CompleteLogIn_ValidCode_ReturnsTheSessionToken()
    {
        AddTwoFactorAccount();
        StartVerification();
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        LoggedInPlayer player = _loginService.CompleteLogIn(answer, _connection, _now);

        Assert.Equal(FakeSessionTokenGenerator.Token, player.SessionToken);
    }

    [Fact]
    public void CompleteLogIn_ValidCode_RecordsTheNicknameOfTheAccount()
    {
        AddTwoFactorAccount();
        StartVerification();
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        _loginService.CompleteLogIn(answer, _connection, _now);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(Nickname, accessLog.EnteredIdentifier);
    }

    [Fact]
    public void CompleteLogIn_ValidCode_ClearsTheFailures()
    {
        Account account = AddTwoFactorAccount();
        account.RecordFailedLogin(_now);
        StartVerification();
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        _loginService.CompleteLogIn(answer, _connection, _now);

        Assert.Equal(NoFailures, account.FailedLoginCount);
    }

    [Fact]
    public void CompleteLogIn_WrongCode_OpensNoSession()
    {
        AddTwoFactorAccount();
        StartVerification();
        Action completeLogIn = CreateCompleteLogIn(WrongCode);

        _ = Record.Exception(completeLogIn);

        Assert.Empty(_unitOfWork.SessionRepository.Sessions);
    }

    [Fact]
    public void CompleteLogIn_NinthWrongCode_KeepsTheOpenSession()
    {
        Account account = AddTwoFactorAccount();
        Session session = AddSession(account);
        Action completeLogIn = CreateCompleteLogIn(WrongCode);

        FailCodesUntilTheLock(completeLogIn);

        Assert.True(session.IsActiveAt(_now));
    }

    [Fact]
    public void CompleteLogIn_NinthWrongCode_LocksTheAccount()
    {
        Account account = AddTwoFactorAccount();
        Action completeLogIn = CreateCompleteLogIn(WrongCode);

        FailCodesUntilTheLock(completeLogIn);

        Assert.True(account.IsLockedAt(_now));
    }

    [Fact]
    public void AbandonLogIn_PendingVerification_RecordsLoginAbandoned()
    {
        AddTwoFactorAccount();
        StartVerification();

        _loginService.AbandonLogIn(FakeSessionTokenGenerator.Token, _connection, _now);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.LoginAbandoned, accessLog.Result);
    }

    [Fact]
    public void CompleteLogIn_AfterAbandon_ThrowsInvalidVerificationException()
    {
        AddTwoFactorAccount();
        StartVerification();
        _loginService.AbandonLogIn(FakeSessionTokenGenerator.Token, _connection, _now);

        Action completeLogIn = CreateCompleteLogIn(FakeTwoFactorProvider.ValidCode);

        Assert.Throws<InvalidVerificationException>(completeLogIn);
    }

    [Fact]
    public void SendEmailCode_WaitingLogin_RecordsLoginEmailCodeSent()
    {
        AddTwoFactorAccount();
        StartVerification();

        _loginService.SendEmailCode(FakeSessionTokenGenerator.Token, _connection, _now);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.LoginEmailCodeSent, accessLog.Result);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_RightCode_ReturnsTheSessionToken()
    {
        AddTwoFactorAccount();
        StartVerification();
        _loginService.SendEmailCode(FakeSessionTokenGenerator.Token, _connection, _now);
        VerificationAnswer answer = CreateAnswer(EmailCode);

        LoggedInPlayer player = _loginService.CompleteLogInWithEmailCode(answer, _connection, _now);

        Assert.Equal(FakeSessionTokenGenerator.Token, player.SessionToken);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_RightCode_RecordsLoginSucceededByEmail()
    {
        AddTwoFactorAccount();
        StartVerification();
        _loginService.SendEmailCode(FakeSessionTokenGenerator.Token, _connection, _now);
        VerificationAnswer answer = CreateAnswer(EmailCode);

        _loginService.CompleteLogInWithEmailCode(answer, _connection, _now);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[^1];
        Assert.Equal(AccessLogResult.LoginSucceededByEmail, accessLog.Result);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_RightCode_ClearsTheFailures()
    {
        Account account = AddTwoFactorAccount();
        account.RecordFailedLogin(_now);
        StartVerification();
        _loginService.SendEmailCode(FakeSessionTokenGenerator.Token, _connection, _now);
        VerificationAnswer answer = CreateAnswer(EmailCode);

        _loginService.CompleteLogInWithEmailCode(answer, _connection, _now);

        Assert.Equal(NoFailures, account.FailedLoginCount);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_RightCode_KeepsTheSecondFactorOn()
    {
        Account account = AddTwoFactorAccount();
        StartVerification();
        _loginService.SendEmailCode(FakeSessionTokenGenerator.Token, _connection, _now);
        VerificationAnswer answer = CreateAnswer(EmailCode);

        _loginService.CompleteLogInWithEmailCode(answer, _connection, _now);

        Assert.True(account.IsTwoFactorEnabled);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_WrongCode_RecordsLoginEmailCodeRejected()
    {
        AddTwoFactorAccount();
        StartVerification();
        _loginService.SendEmailCode(FakeSessionTokenGenerator.Token, _connection, _now);
        Action completeLogIn = CreateCompleteLogInWithEmailCode(WrongCode);

        _ = Record.Exception(completeLogIn);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[^1];
        Assert.Equal(AccessLogResult.LoginEmailCodeRejected, accessLog.Result);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_WrongCode_OpensNoSession()
    {
        AddTwoFactorAccount();
        StartVerification();
        _loginService.SendEmailCode(FakeSessionTokenGenerator.Token, _connection, _now);
        Action completeLogIn = CreateCompleteLogInWithEmailCode(WrongCode);

        _ = Record.Exception(completeLogIn);

        Assert.Empty(_unitOfWork.SessionRepository.Sessions);
    }

    [Fact]
    public void AbandonLogIn_WithAnEmailCode_InvalidatesTheEmailCode()
    {
        AddTwoFactorAccount();
        StartVerification();
        _loginService.SendEmailCode(FakeSessionTokenGenerator.Token, _connection, _now);

        _loginService.AbandonLogIn(FakeSessionTokenGenerator.Token, _connection, _now);

        VerificationCode emailCode = _unitOfWork.VerificationCodeRepository.VerificationCodes.Last();
        Assert.Equal(VerificationStatus.Invalidated, emailCode.Status);
    }

    [Fact]
    public void LogIn_SuspensionOver_ReactivatesTheAccount()
    {
        Account account = AddSuspendedAccount(_now.AddDays(-1));
        AccessAttempt attempt = CreateAttempt(Nickname);

        _loginService.LogIn(attempt, Password);

        Assert.Equal(AccountStatus.Active, account.AccountStatus);
    }

    [Fact]
    public void LogIn_SuspensionOver_SavesTheLiftBeforeReloadingTheAccount()
    {
        AddSuspendedAccount(_now.AddDays(-1));
        _unitOfWork.AccountRepository.ChangeWhileWaiting = CountSavesWhenLocking;
        AccessAttempt attempt = CreateAttempt(Nickname);

        _loginService.LogIn(attempt, Password);

        Assert.Equal(CountAndSuspensionSaves, _saveCountWhenLocking);
    }

    [Fact]
    public void LogIn_SuspensionOver_RecordsLiftInModerationLog()
    {
        Account account = AddSuspendedAccount(_now.AddDays(-1));
        AccessAttempt attempt = CreateAttempt(Nickname);

        _loginService.LogIn(attempt, Password);

        ModerationLogEntry logEntry = Assert.Single(_unitOfWork.ModerationLogRepository.Entries);
        Assert.Equal(
            (ModerationAction.SuspensionLifted, account.AccountId),
            (logEntry.Action, logEntry.AffectedAccountId));
    }

    [Fact]
    public void LogIn_SuspensionInEffect_RecordsNothingInModerationLog()
    {
        AddSuspendedAccount(_now.AddDays(1));
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        _ = Record.Exception(logIn);

        Assert.Empty(_unitOfWork.ModerationLogRepository.Entries);
    }

    [Fact]
    public void LogIn_SuspensionInEffect_ThrowsAccountRestrictedException()
    {
        AddSuspendedAccount(_now.AddDays(1));
        AccessAttempt attempt = CreateAttempt(Nickname);

        Action logIn = () => _loginService.LogIn(attempt, Password);

        Assert.Throws<AccountRestrictedException>(logIn);
    }

    [Fact]
    public void LogIn_SuspensionInEffect_SaysWhenItEnds()
    {
        DateTime suspensionEnd = _now.AddDays(1);
        AddSuspendedAccount(suspensionEnd);
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        Exception? exception = Record.Exception(logIn);

        var rejection = exception as AccountRestrictedException;
        Assert.Equal(suspensionEnd, rejection?.SuspendedUntil);
    }

    [Fact]
    public void LogIn_ActiveAccountWithSuspensionInEffect_ThrowsSuspended()
    {
        Account account = AddActiveAccount(Nickname);
        AddSanction(account, SuspendingStrike);
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        Exception? exception = Record.Exception(logIn);

        var rejection = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.Suspended, rejection?.Restriction);
    }

    [Fact]
    public void LogIn_ActiveAccountWithBanInEffect_RestoresTheBannedStatus()
    {
        Account account = AddActiveAccount(Nickname);
        AddSanction(account, SuspendingStrike);
        AddSanction(account, BanningStrike);
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        _ = Record.Exception(logIn);

        Assert.Equal(AccountStatus.Banned, account.AccountStatus);
    }

    [Fact]
    public void LogIn_ActiveAccountWithBanInEffect_RecordsAccountSanctioned()
    {
        Account account = AddActiveAccount(Nickname);
        AddSanction(account, BanningStrike);
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        _ = Record.Exception(logIn);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.AccountSanctioned, accessLog.Result);
    }

    [Fact]
    public void CompleteLogIn_SanctionedAfterThePassword_ThrowsBanned()
    {
        Account account = AddTwoFactorAccount();
        StartVerification();
        Sanction ban = AddSanction(account, BanningStrike);
        account.ApplySanction(ban);
        Action completeLogIn = CreateCompleteLogIn(FakeTwoFactorProvider.ValidCode);

        Exception? exception = Record.Exception(completeLogIn);

        var rejection = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.Banned, rejection?.Restriction);
    }

    [Fact]
    public void CompleteLogIn_SanctionedAfterThePassword_OpensNoSession()
    {
        Account account = AddTwoFactorAccount();
        StartVerification();
        AddSanction(account, BanningStrike);
        Action completeLogIn = CreateCompleteLogIn(FakeTwoFactorProvider.ValidCode);

        _ = Record.Exception(completeLogIn);

        Assert.Empty(_unitOfWork.SessionRepository.Sessions);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_SanctionedAfterThePassword_ThrowsBanned()
    {
        Account account = AddTwoFactorAccount();
        StartVerification();
        _loginService.SendEmailCode(FakeSessionTokenGenerator.Token, _connection, _now);
        AddSanction(account, BanningStrike);
        Action completeLogIn = CreateCompleteLogInWithEmailCode(EmailCode);

        Exception? exception = Record.Exception(completeLogIn);

        var rejection = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.Banned, rejection?.Restriction);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_SanctionedAfterThePassword_OpensNoSession()
    {
        Account account = AddTwoFactorAccount();
        StartVerification();
        _loginService.SendEmailCode(FakeSessionTokenGenerator.Token, _connection, _now);
        AddSanction(account, BanningStrike);
        Action completeLogIn = CreateCompleteLogInWithEmailCode(EmailCode);

        _ = Record.Exception(completeLogIn);

        Assert.Empty(_unitOfWork.SessionRepository.Sessions);
    }

    [Fact]
    public void LogIn_BannedWhileTheSuspensionIsLifted_OpensNoSession()
    {
        AddSuspendedAccount(_now.AddDays(-1));
        _unitOfWork.AccountRepository.ChangeWhileWaiting = RecordBanAfterTheCheck;
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, Password);

        _ = Record.Exception(logIn);

        Assert.Empty(_unitOfWork.SessionRepository.Sessions);
    }

    [Fact]
    public void LogIn_SecondFactorTurnedOffAfterTheCheck_AsksForAnotherCheck()
    {
        AddTwoFactorAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = TurnOffTwoFactorAfterTheCheck;
        AccessAttempt attempt = CreateAttempt(Nickname);

        Action logIn = () => _loginService.LogIn(attempt, Password);

        Assert.Throws<ConcurrentChangeException>(logIn);
    }

    [Fact]
    public void LogIn_TwoFactorAccountWithANewPassword_StartsNoVerification()
    {
        AddTwoFactorAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = ReplacePasswordAfterTheCheck;

        StartVerification();

        Assert.Empty(_unitOfWork.VerificationCodeRepository.VerificationCodes);
    }

    [Fact]
    public void LogIn_TwoFactorAccount_SavesTheVerificationInATransaction()
    {
        AddTwoFactorAccount();

        StartVerification();

        Assert.Equal(CheckAndSessionLocks, _unitOfWork.CompletedTransactionCount);
    }

    [Fact]
    public void CompleteLogIn_ValidCode_OpensTheSessionInATransaction()
    {
        AddTwoFactorAccount();
        StartVerification();
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        _loginService.CompleteLogIn(answer, _connection, _now);

        Assert.Equal(CheckCodeAndSessionTransactions, _unitOfWork.CompletedTransactionCount);
    }

    [Fact]
    public void CompleteLogIn_SuspendedWhileOpeningTheSession_AsksForAnotherCheck()
    {
        AddTwoFactorAccount();
        StartVerification();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = SuspendAccount;

        Action completeLogIn = CreateCompleteLogIn(FakeTwoFactorProvider.ValidCode);

        Assert.Throws<ConcurrentChangeException>(completeLogIn);
    }

    [Fact]
    public void CompleteLogIn_SuspendedWhileOpeningTheSession_OpensNoSession()
    {
        AddTwoFactorAccount();
        StartVerification();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = SuspendAccount;
        Action completeLogIn = CreateCompleteLogIn(FakeTwoFactorProvider.ValidCode);

        _ = Record.Exception(completeLogIn);

        Assert.Empty(_unitOfWork.SessionRepository.Sessions);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_SuspendedWhileOpeningTheSession_OpensNoSession()
    {
        AddTwoFactorAccount();
        StartVerification();
        _loginService.SendEmailCode(FakeSessionTokenGenerator.Token, _connection, _now);
        _unitOfWork.AccountRepository.ChangeWhileWaiting = SuspendAccount;
        Action completeLogIn = CreateCompleteLogInWithEmailCode(EmailCode);

        _ = Record.Exception(completeLogIn);

        Assert.Empty(_unitOfWork.SessionRepository.Sessions);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_RightCode_LocksTheAccountBeforeSaving()
    {
        AddTwoFactorAccount();
        StartVerification();
        _loginService.SendEmailCode(FakeSessionTokenGenerator.Token, _connection, _now);
        int earlierLocks = _unitOfWork.AccountRepository.LockCount;
        _unitOfWork.WhenSaving = RecordLocksWhenSaving;
        VerificationAnswer answer = CreateAnswer(EmailCode);

        _loginService.CompleteLogInWithEmailCode(answer, _connection, _now);

        Assert.NotEqual(earlierLocks, _lockCountsWhenSaving[0]);
    }

    private Sanction AddSanction(Account account, int strikeNumber)
    {
        var sanction = Sanction.ForStrike(account.AccountId, strikeNumber, _now);
        _unitOfWork.SanctionRepository.AddSanction(sanction);
        return sanction;
    }

    private void ReplacePasswordAfterTheCheck(Account account)
    {
        _lockCount++;
        if (_lockCount == CheckAndSessionLocks)
        {
            byte[] passwordHash = FakePasswordHasher.ComputeHash(OtherPassword);
            account.ChangePassword(passwordHash, _salt);
        }
    }

    private void RecordBanAfterTheCheck(Account account)
    {
        _lockCount++;
        if (_lockCount == CheckAndSessionLocks)
        {
            AddSanction(account, BanningStrike);
        }
    }

    private void TurnOffTwoFactorAfterTheCheck(Account account)
    {
        _lockCount++;
        if (_lockCount == CheckAndSessionLocks)
        {
            account.DisableTwoFactor();
        }
    }

    private void TurnOnTwoFactorAfterTheCheck(Account account)
    {
        _lockCount++;
        if (_lockCount == CheckAndSessionLocks)
        {
            account.StartTwoFactorSetup(FakeTwoFactorProvider.StoredSecret);
            account.EnableTwoFactor();
        }
    }

    private void LockAccountAfterTheCheck(Account account)
    {
        _lockCount++;
        if (_lockCount == CheckAndSessionLocks)
        {
            LockAccount(account);
        }
    }

    private void SuspendAccountAfterTheCheck(Account account)
    {
        _lockCount++;
        if (_lockCount == CheckAndSessionLocks)
        {
            SuspendAccount(account);
        }
    }

    private static void SuspendAccount(Account account)
    {
        var sanction = new Sanction(account.AccountId, SanctionScope.Account, _now.AddDays(1));
        account.ApplySanction(sanction);
    }

    private void RecordLocksWhenSaving()
    {
        _lockCountsWhenSaving.Add(_unitOfWork.AccountRepository.LockCount);
    }

    private void CountSavesWhenLocking(Account account)
    {
        _saveCountWhenLocking = _unitOfWork.SaveCount;
    }

    private void LogInWithAnOutdatedClient()
    {
        var attempt = new AccessAttempt(Nickname, _outdatedConnection, _now);
        Action logIn = () => _loginService.LogIn(attempt, Password);
        _ = Record.Exception(logIn);
    }

    private static AccessAttempt CreateAttempt(string identifier)
    {
        return new AccessAttempt(identifier, _connection, _now);
    }

    private Account AddActiveAccount(string nickname)
    {
        Account account = AddPendingAccount(nickname);
        account.Activate();
        return account;
    }

    private void AddDeletedAccount()
    {
        Account account = AddActiveAccount(Nickname);
        FakeAccounts.MarkDeleted(account);
    }

    private Account AddSuspendedAccount(DateTime suspensionEnd)
    {
        Account account = AddActiveAccount(Nickname);
        var sanction = new Sanction(account.AccountId, SanctionScope.Account, suspensionEnd);
        account.ApplySanction(sanction);
        _unitOfWork.SanctionRepository.Add(sanction);
        return account;
    }

    private Account AddPendingAccount(string nickname)
    {
        Account account = AccountSampleFactory.CreatePending(nickname, Email);
        byte[] passwordHash = FakePasswordHasher.ComputeHash(Password);
        account.ChangePassword(passwordHash, _salt);
        _unitOfWork.AccountRepository.AddAccount(account);
        return account;
    }

    private static void LockAccount(Account account)
    {
        for (int failureIndex = 0; failureIndex < FailuresThatLock; failureIndex++)
        {
            account.RecordFailedLogin(_now);
        }
    }

    private Account AddTwoFactorAccount()
    {
        Account account = AddActiveAccount(Nickname);
        account.StartTwoFactorSetup(FakeTwoFactorProvider.StoredSecret);
        account.RecordTwoFactorStep(EarlierTimeStep);
        account.EnableTwoFactor();
        return account;
    }

    private Session AddSession(Account account)
    {
        var session = new Session(account.AccountId, _tokenHashOfAnotherDevice, _now, _connection);
        _unitOfWork.SessionRepository.Add(session);
        return session;
    }

    private void FailCodesUntilTheLock(Action enterWrongCode)
    {
        for (int codeIndex = 0; codeIndex < WrongCodesThatLock; codeIndex++)
        {
            if (codeIndex % WrongCodesInAStep == 0)
            {
                StartVerification();
            }

            _ = Record.Exception(enterWrongCode);
        }
    }

    private void StartVerification()
    {
        AccessAttempt attempt = CreateAttempt(Nickname);
        Action logIn = () => _loginService.LogIn(attempt, Password);
        _ = Record.Exception(logIn);
    }

    private Action CreateCompleteLogIn(string code)
    {
        VerificationAnswer answer = CreateAnswer(code);
        return () => _loginService.CompleteLogIn(answer, _connection, _now);
    }

    private Action CreateCompleteLogInWithEmailCode(string code)
    {
        VerificationAnswer answer = CreateAnswer(code);
        return () => _loginService.CompleteLogInWithEmailCode(answer, _connection, _now);
    }

    private static VerificationAnswer CreateAnswer(string code)
    {
        return new VerificationAnswer(FakeSessionTokenGenerator.Token, code);
    }
}
