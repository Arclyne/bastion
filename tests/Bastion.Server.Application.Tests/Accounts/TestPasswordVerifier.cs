using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.Passwords;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using NSubstitute;
using NSubstitute.Core;
using Xunit;

namespace Bastion.Server.Application.Tests.Accounts;

public sealed class TestPasswordVerifier
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";
    private const string Password = "Secret#2026";
    private const string WrongPassword = "Wrong#2026";
    private const string OtherPassword = "Laberinto#77";
    private const int FailuresBeforeLock = 2;
    private const int FailuresThatLock = 3;
    private const byte NoFailures = 0;
    private const byte OneFailure = 1;
    private const byte TwoFailures = 2;
    private const int OneTransaction = 1;
    private const int NoTransactions = 0;
    private const int OneSave = 1;
    private const int SessionAgeHours = 1;
    private const int ExpiredSessionAgeDays = 365;

    private static readonly DateTime _now = new(2026, 12, 29, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new("10.0.0.7", "device-1", "0.1.0");
    private static readonly AccessAttempt _access = new(Nickname, _connection, _now);
    private static readonly byte[] _salt = [9];
    private static readonly byte[] _tokenHash = [4, 5, 6];

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly ISessionChannelCloser _sessionChannelCloser = Substitute.For<ISessionChannelCloser>();
    private readonly PasswordVerifier _passwordVerifier;
    private int _transactionCountWhenClosing;

    public TestPasswordVerifier()
    {
        var passwordHasher = new FakePasswordHasher();
        _passwordVerifier = new PasswordVerifier(_unitOfWork, passwordHasher, _sessionChannelCloser);
    }

    [Fact]
    public void CheckPassword_RightPassword_ReturnsTrue()
    {
        Account account = AddAccount();
        var attempt = new PasswordAttempt(Password, _access, PasswordUse.LogIn);

        bool isAccepted = _passwordVerifier.CheckPassword(account, attempt);

        Assert.True(isAccepted);
    }

    [Fact]
    public void CheckPassword_WrongPassword_ReturnsFalse()
    {
        Account account = AddAccount();
        var attempt = new PasswordAttempt(WrongPassword, _access, PasswordUse.LogIn);

        bool isAccepted = _passwordVerifier.CheckPassword(account, attempt);

        Assert.False(isAccepted);
    }

    [Fact]
    public void CheckPassword_WrongPassword_CountsTheFailure()
    {
        Account account = AddAccount();
        var attempt = new PasswordAttempt(WrongPassword, _access, PasswordUse.LogIn);

        _passwordVerifier.CheckPassword(account, attempt);

        Assert.Equal(OneFailure, account.FailedLoginCount);
    }

    [Fact]
    public void CheckPassword_WrongPassword_RecordsWrongPassword()
    {
        Account account = AddAccount();
        var attempt = new PasswordAttempt(WrongPassword, _access, PasswordUse.LogIn);

        _passwordVerifier.CheckPassword(account, attempt);

        AccessLog accessLog = Assert.Single(_unitOfWork.AccessLogRepository.AccessLogs);
        Assert.Equal(AccessLogResult.WrongPassword, accessLog.Result);
    }

    [Fact]
    public void CheckPassword_WrongPassword_RunsInOneTransaction()
    {
        Account account = AddAccount();
        var attempt = new PasswordAttempt(WrongPassword, _access, PasswordUse.LogIn);

        _passwordVerifier.CheckPassword(account, attempt);

        Assert.Equal(OneTransaction, _unitOfWork.TransactionCount);
    }

    [Fact]
    public void CheckPassword_FailedElsewhereMeanwhile_CountsOnTopOfThatFailure()
    {
        Account account = AddAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = FailOnce;
        var attempt = new PasswordAttempt(WrongPassword, _access, PasswordUse.LogIn);

        _passwordVerifier.CheckPassword(account, attempt);

        Assert.Equal(TwoFailures, account.FailedLoginCount);
    }

    [Fact]
    public void CheckPassword_PasswordChangedMeanwhile_AsksForAnotherCheck()
    {
        Account account = AddAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = ReplacePassword;
        var attempt = new PasswordAttempt(Password, _access, PasswordUse.LogIn);

        Action checkPassword = () => _passwordVerifier.CheckPassword(account, attempt);

        Assert.Throws<ConcurrentChangeException>(checkPassword);
    }

    [Fact]
    public void CheckPassword_PasswordChangedMeanwhile_CountsNoFailure()
    {
        Account account = AddAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = ReplacePassword;
        var attempt = new PasswordAttempt(WrongPassword, _access, PasswordUse.LogIn);
        Action checkPassword = () => _passwordVerifier.CheckPassword(account, attempt);

        _ = Record.Exception(checkPassword);

        Assert.Equal(NoFailures, account.FailedLoginCount);
    }

    [Fact]
    public void CheckPassword_LockedMeanwhile_CountsNoAttempt()
    {
        Account account = AddAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = Lock;
        var attempt = new PasswordAttempt(WrongPassword, _access, PasswordUse.LogIn);
        Action checkPassword = () => _passwordVerifier.CheckPassword(account, attempt);

        _ = Record.Exception(checkPassword);

        Assert.Equal(FailuresThatLock, account.FailedLoginCount);
    }

    [Fact]
    public void CheckPassword_LockedMeanwhileWithRightPassword_ThrowsAccountLocked()
    {
        Account account = AddAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = Lock;
        var attempt = new PasswordAttempt(Password, _access, PasswordUse.LogIn);
        Action checkPassword = () => _passwordVerifier.CheckPassword(account, attempt);

        Exception? exception = Record.Exception(checkPassword);

        var restriction = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.Locked, restriction?.Restriction);
    }

    [Fact]
    public void CheckPassword_LockedMeanwhile_RecordsAccountLocked()
    {
        Account account = AddAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = Lock;
        var attempt = new PasswordAttempt(Password, _access, PasswordUse.LogIn);
        Action checkPassword = () => _passwordVerifier.CheckPassword(account, attempt);

        _ = Record.Exception(checkPassword);

        AccessLog accessLog = Assert.Single(_unitOfWork.AccessLogRepository.AccessLogs);
        Assert.Equal(AccessLogResult.AccountLocked, accessLog.Result);
    }

    [Fact]
    public void CheckPassword_RightPasswordToLogIn_ClearsTheFailures()
    {
        Account account = AddAccount();
        RecordFailures(account, FailuresBeforeLock);
        var attempt = new PasswordAttempt(Password, _access, PasswordUse.LogIn);

        _passwordVerifier.CheckPassword(account, attempt);

        Assert.Equal(NoFailures, account.FailedLoginCount);
    }

    [Fact]
    public void CheckPassword_RightPasswordToLogIn_SavesTheClearedCount()
    {
        Account account = AddAccount();
        var attempt = new PasswordAttempt(Password, _access, PasswordUse.LogIn);

        _passwordVerifier.CheckPassword(account, attempt);

        Assert.Equal(OneSave, _unitOfWork.SaveCount);
    }

    [Theory]
    [InlineData(PasswordUse.LogIn)]
    [InlineData(PasswordUse.AccountSettings)]
    public void CheckPassword_RightPasswordWithTwoFactor_KeepsTheFailures(PasswordUse use)
    {
        Account account = AddAccount();
        account.StartTwoFactorSetup(FakeTwoFactorProvider.StoredSecret);
        account.EnableTwoFactor();
        RecordFailures(account, FailuresBeforeLock);
        var attempt = new PasswordAttempt(Password, _access, use);

        _passwordVerifier.CheckPassword(account, attempt);

        Assert.Equal(TwoFailures, account.FailedLoginCount);
    }

    [Fact]
    public void CheckPassword_RightPasswordInAccountSettings_ClearsTheFailures()
    {
        Account account = AddAccount();
        RecordFailures(account, FailuresBeforeLock);
        var attempt = new PasswordAttempt(Password, _access, PasswordUse.AccountSettings);

        _passwordVerifier.CheckPassword(account, attempt);

        Assert.Equal(NoFailures, account.FailedLoginCount);
    }

    [Fact]
    public void CheckPassword_LockedAccount_OpensNoTransaction()
    {
        Account account = AddAccount();
        RecordFailures(account, FailuresThatLock);
        var attempt = new PasswordAttempt(Password, _access, PasswordUse.LogIn);
        Action checkPassword = () => _passwordVerifier.CheckPassword(account, attempt);

        _ = Record.Exception(checkPassword);

        Assert.Equal(NoTransactions, _unitOfWork.TransactionCount);
    }

    [Theory]
    [InlineData(PasswordUse.LogIn)]
    [InlineData(PasswordUse.AccountSettings)]
    public void CheckPassword_WrongPasswordThatLocks_SaysTooManyAttempts(PasswordUse use)
    {
        Account account = AddAccount();
        RecordFailures(account, FailuresBeforeLock);
        var attempt = new PasswordAttempt(WrongPassword, _access, use);
        Action checkPassword = () => _passwordVerifier.CheckPassword(account, attempt);

        Exception? exception = Record.Exception(checkPassword);

        var restriction = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.TooManyAttempts, restriction?.Restriction);
    }

    [Fact]
    public void CheckPassword_LockFromAccountSettings_ClosesTheSession()
    {
        Account account = AddAccount();
        Session session = AddSession(account, _now.AddHours(-SessionAgeHours));
        RecordFailures(account, FailuresBeforeLock);
        var attempt = new PasswordAttempt(WrongPassword, _access, PasswordUse.AccountSettings);
        Action checkPassword = () => _passwordVerifier.CheckPassword(account, attempt);

        _ = Record.Exception(checkPassword);

        Assert.Equal(SessionCloseReason.CredentialsChanged, session.CloseReason);
    }

    [Fact]
    public void CheckPassword_LockFromLogIn_KeepsTheSessionOpen()
    {
        Account account = AddAccount();
        Session session = AddSession(account, _now.AddHours(-SessionAgeHours));
        RecordFailures(account, FailuresBeforeLock);
        var attempt = new PasswordAttempt(WrongPassword, _access, PasswordUse.LogIn);
        Action checkPassword = () => _passwordVerifier.CheckPassword(account, attempt);

        _ = Record.Exception(checkPassword);

        Assert.True(session.IsActiveAt(_now));
    }

    [Fact]
    public void CheckPassword_OneFailureFromAccountSettings_KeepsTheSessionOpen()
    {
        Account account = AddAccount();
        Session session = AddSession(account, _now.AddHours(-SessionAgeHours));
        var attempt = new PasswordAttempt(WrongPassword, _access, PasswordUse.AccountSettings);

        _passwordVerifier.CheckPassword(account, attempt);

        Assert.True(session.IsActiveAt(_now));
    }

    [Fact]
    public void CheckPassword_LockedAccountFromAccountSettings_KeepsTheSessionOpen()
    {
        Account account = AddAccount();
        Session session = AddSession(account, _now.AddHours(-SessionAgeHours));
        RecordFailures(account, FailuresThatLock);
        var attempt = new PasswordAttempt(Password, _access, PasswordUse.AccountSettings);
        Action checkPassword = () => _passwordVerifier.CheckPassword(account, attempt);

        _ = Record.Exception(checkPassword);

        Assert.True(session.IsActiveAt(_now));
    }

    [Fact]
    public void CheckPassword_LockWithExpiredSession_LeavesItAsItWas()
    {
        Account account = AddAccount();
        Session expiredSession = AddSession(account, _now.AddDays(-ExpiredSessionAgeDays));
        RecordFailures(account, FailuresBeforeLock);
        var attempt = new PasswordAttempt(WrongPassword, _access, PasswordUse.AccountSettings);
        Action checkPassword = () => _passwordVerifier.CheckPassword(account, attempt);

        _ = Record.Exception(checkPassword);

        Assert.Null(expiredSession.EndedAt);
    }

    [Fact]
    public void CheckPassword_LockFromAccountSettings_ClosesTheChannelsOfTheAccount()
    {
        Account account = AddAccount();
        RecordFailures(account, FailuresBeforeLock);
        var attempt = new PasswordAttempt(WrongPassword, _access, PasswordUse.AccountSettings);
        Action checkPassword = () => _passwordVerifier.CheckPassword(account, attempt);

        _ = Record.Exception(checkPassword);

        _sessionChannelCloser.Received(1).CloseAccountChannels(account.AccountId);
    }

    [Fact]
    public void CheckPassword_LockFromAccountSettings_ClosesTheChannelsAfterTheTransaction()
    {
        Account account = AddAccount();
        RecordFailures(account, FailuresBeforeLock);
        _sessionChannelCloser
            .When(channelCloser => channelCloser.CloseAccountChannels(account.AccountId))
            .Do(RecordTransactionCount);
        var attempt = new PasswordAttempt(WrongPassword, _access, PasswordUse.AccountSettings);
        Action checkPassword = () => _passwordVerifier.CheckPassword(account, attempt);

        _ = Record.Exception(checkPassword);

        Assert.Equal(OneTransaction, _transactionCountWhenClosing);
    }

    [Fact]
    public void CheckPassword_LockFromLogIn_KeepsTheChannelsOpen()
    {
        Account account = AddAccount();
        RecordFailures(account, FailuresBeforeLock);
        var attempt = new PasswordAttempt(WrongPassword, _access, PasswordUse.LogIn);
        Action checkPassword = () => _passwordVerifier.CheckPassword(account, attempt);

        _ = Record.Exception(checkPassword);

        _sessionChannelCloser.DidNotReceiveWithAnyArgs().CloseAccountChannels(default);
    }

    [Fact]
    public void CheckPassword_OneFailureFromAccountSettings_KeepsTheChannelsOpen()
    {
        Account account = AddAccount();
        var attempt = new PasswordAttempt(WrongPassword, _access, PasswordUse.AccountSettings);

        _passwordVerifier.CheckPassword(account, attempt);

        _sessionChannelCloser.DidNotReceiveWithAnyArgs().CloseAccountChannels(default);
    }

    private void RecordTransactionCount(CallInfo channelClosing)
    {
        _transactionCountWhenClosing = _unitOfWork.CompletedTransactionCount;
    }

    private Account AddAccount()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        byte[] passwordHash = FakePasswordHasher.ComputeHash(Password);
        account.ChangePassword(passwordHash, _salt);
        account.Activate();
        _unitOfWork.AccountRepository.AddAccount(account);
        return account;
    }

    private Session AddSession(Account account, DateTime startedAt)
    {
        var session = new Session(account.AccountId, _tokenHash, startedAt, _connection);
        _unitOfWork.SessionRepository.Add(session);
        return session;
    }

    private static void FailOnce(Account account)
    {
        RecordFailures(account, OneFailure);
    }

    private static void ReplacePassword(Account account)
    {
        byte[] passwordHash = FakePasswordHasher.ComputeHash(OtherPassword);
        account.ChangePassword(passwordHash, _salt);
    }

    private static void Lock(Account account)
    {
        RecordFailures(account, FailuresThatLock);
    }

    private static void RecordFailures(Account account, int failureCount)
    {
        for (int failureIndex = 0; failureIndex < failureCount; failureIndex++)
        {
            account.RecordFailedLogin(_now);
        }
    }
}
