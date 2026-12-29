using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Common;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.TwoFactor;
using Bastion.Server.Application.Tests.Fakes;
using Xunit;

namespace Bastion.Server.Application.Tests.Accounts;

public sealed class TestTwoFactorVerifier
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";
    private const string WrongCode = "000000";
    private const long EarlierTimeStep = FakeTwoFactorProvider.ValidCodeTimeStep - 10;
    private const int VerificationMinutes = 5;
    private const int MinutesAfterExpiry = 6;
    private const int TwoAttemptsLeft = 2;
    private const int FailuresThatLock = 3;
    private const int FailuresBeforeLock = 2;
    private const byte OneFailure = 1;

    private static readonly DateTime _now = new(2026, 11, 27, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _expectedExpiry = _now.AddMinutes(VerificationMinutes);
    private static readonly DateTime _afterExpiry = _now.AddMinutes(MinutesAfterExpiry);
    private static readonly ClientConnection _connection = new("10.0.0.7", "device-1", "0.1.0");

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly TwoFactorVerifier _verifier;

    public TestTwoFactorVerifier()
    {
        var tokenGenerator = new FakeSessionTokenGenerator();
        var twoFactorProvider = new FakeTwoFactorProvider();
        _verifier = new TwoFactorVerifier(_unitOfWork, tokenGenerator, twoFactorProvider);
    }

    [Fact]
    public void Start_TwoFactorAccount_ReturnsTheVerificationToken()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);

        PendingVerification pendingVerification = _verifier.Start(account, _now);

        Assert.Equal(FakeSessionTokenGenerator.Token, pendingVerification.VerificationToken);
    }

    [Fact]
    public void Start_TwoFactorAccount_ExpiresInFiveMinutes()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);

        PendingVerification pendingVerification = _verifier.Start(account, _now);

        Assert.Equal(_expectedExpiry, pendingVerification.ExpiresAt);
    }

    [Fact]
    public void Start_SecondTime_InvalidatesTheFirst()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);

        _verifier.Start(account, _now);

        VerificationCode firstVerification = _unitOfWork.VerificationCodeRepository.VerificationCodes[0];
        Assert.Equal(VerificationStatus.Invalidated, firstVerification.Status);
    }

    [Fact]
    public void Verify_ValidCode_ReturnsTheAccount()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        Account verifiedAccount = _verifier.Verify(answer, _connection, _now);

        Assert.Same(account, verifiedAccount);
    }

    [Fact]
    public void Verify_ValidCode_MarksTheVerificationUsed()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        _verifier.Verify(answer, _connection, _now);

        VerificationCode verification = _unitOfWork.VerificationCodeRepository.VerificationCodes[0];
        Assert.Equal(VerificationStatus.Used, verification.Status);
    }

    [Fact]
    public void Verify_WrongCode_LeavesTwoAttempts()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);

        Exception? exception = Record.Exception(verify);

        var rejection = exception as AuthenticatorCodeRejectedException;
        Assert.Equal(TwoAttemptsLeft, rejection?.RemainingAttempts);
    }

    [Fact]
    public void Verify_ThirdWrongCode_ThrowsAttemptsExhausted()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);
        _ = Record.Exception(verify);
        _ = Record.Exception(verify);

        Exception? exception = Record.Exception(verify);

        var rejection = exception as AuthenticatorCodeRejectedException;
        Assert.Equal(AuthenticatorCodeRejection.AttemptsExhausted, rejection?.Rejection);
    }

    [Fact]
    public void Verify_ThirdWrongCode_RecordsTwoFactorFailed()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);
        _ = Record.Exception(verify);
        _ = Record.Exception(verify);

        _ = Record.Exception(verify);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.TwoFactorFailed, accessLog.Result);
    }

    [Fact]
    public void Verify_ThirdWrongCode_CountsTheFailure()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);
        _ = Record.Exception(verify);
        _ = Record.Exception(verify);

        _ = Record.Exception(verify);

        Assert.Equal(OneFailure, account.FailedLoginCount);
    }

    [Fact]
    public void Verify_ThirdWrongCodeAcrossTwoSteps_CountsTheFailure()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        FailTwoCodesInANewStep(account);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);

        _ = Record.Exception(verify);

        Assert.Equal(OneFailure, account.FailedLoginCount);
    }

    [Fact]
    public void Verify_ThirdWrongCodeAcrossTwoSteps_RecordsTwoFactorFailed()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        FailTwoCodesInANewStep(account);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);

        _ = Record.Exception(verify);

        IEnumerable<AccessLogResult> recordedResults =
            _unitOfWork.AccessLogRepository.AccessLogs.Select(accessLog => accessLog.Result);
        Assert.Equal([AccessLogResult.TwoFactorFailed], recordedResults);
    }

    [Fact]
    public void Verify_WrongCodeThatLocksMidStep_ThrowsAccountLocked()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        RecordFailedLogins(account, FailuresBeforeLock);
        FailTwoCodesInANewStep(account);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);

        Exception? exception = Record.Exception(verify);

        var restriction = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.Locked, restriction?.Restriction);
    }

    [Fact]
    public void Verify_WrongCodeThatLocksMidStep_EndsTheStep()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        RecordFailedLogins(account, FailuresBeforeLock);
        FailTwoCodesInANewStep(account);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);

        _ = Record.Exception(verify);

        Lookup<VerificationCode> pendingStep = _verifier.FindPending(FakeSessionTokenGenerator.Token);
        Assert.False(pendingStep.IsFound);
    }

    [Fact]
    public void Verify_CodeOfAUsedTimeStep_ThrowsCodeAlreadyUsed()
    {
        Account account = AddTwoFactorAccount(FakeTwoFactorProvider.ValidCodeTimeStep);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, FakeTwoFactorProvider.ValidCode);

        Exception? exception = Record.Exception(verify);

        var rejection = exception as AuthenticatorCodeRejectedException;
        Assert.Equal(AuthenticatorCodeRejection.CodeAlreadyUsed, rejection?.Rejection);
    }

    [Fact]
    public void Verify_CodeOfAUsedTimeStep_LeavesTwoAttempts()
    {
        Account account = AddTwoFactorAccount(FakeTwoFactorProvider.ValidCodeTimeStep);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, FakeTwoFactorProvider.ValidCode);

        Exception? exception = Record.Exception(verify);

        var rejection = exception as AuthenticatorCodeRejectedException;
        Assert.Equal(TwoAttemptsLeft, rejection?.RemainingAttempts);
    }

    [Fact]
    public void Verify_ThirdWrongCodeAfterTwoFailures_ThrowsAccountLocked()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        RecordFailedLogins(account, FailuresBeforeLock);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);
        _ = Record.Exception(verify);
        _ = Record.Exception(verify);

        Exception? exception = Record.Exception(verify);

        var restriction = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.Locked, restriction?.Restriction);
    }

    [Fact]
    public void Verify_AfterExpiry_ThrowsInvalidVerificationException()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);

        Action verify = CreateVerify(_afterExpiry, FakeTwoFactorProvider.ValidCode);

        Assert.Throws<InvalidVerificationException>(verify);
    }

    [Fact]
    public void Verify_AfterExpiry_RecordsTwoFactorFailed()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_afterExpiry, FakeTwoFactorProvider.ValidCode);

        _ = Record.Exception(verify);

        IEnumerable<AccessLogResult> recordedResults =
            _unitOfWork.AccessLogRepository.AccessLogs.Select(accessLog => accessLog.Result);
        Assert.Equal([AccessLogResult.TwoFactorFailed], recordedResults);
    }

    [Fact]
    public void Verify_UsedVerification_ThrowsInvalidVerificationException()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        Action firstVerify = CreateVerify(_now, FakeTwoFactorProvider.ValidCode);
        firstVerify();

        Action secondVerify = CreateVerify(_now, FakeTwoFactorProvider.ValidCode);

        Assert.Throws<InvalidVerificationException>(secondVerify);
    }

    [Fact]
    public void Verify_LockedAccount_ThrowsAccountLocked()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        RecordFailedLogins(account, FailuresThatLock);
        Action verify = CreateVerify(_now, FakeTwoFactorProvider.ValidCode);

        Exception? exception = Record.Exception(verify);

        var restriction = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.Locked, restriction?.Restriction);
    }

    private Account AddTwoFactorAccount(long lastUsedTimeStep)
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        account.Activate();
        account.StartTwoFactorSetup(FakeTwoFactorProvider.StoredSecret);
        account.RecordTwoFactorStep(lastUsedTimeStep);
        account.EnableTwoFactor();
        _unitOfWork.AccountRepository.AddAccount(account);
        return account;
    }

    private void FailTwoCodesInANewStep(Account account)
    {
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);
        _ = Record.Exception(verify);
        _ = Record.Exception(verify);
    }

    private Action CreateVerify(DateTime now, string code)
    {
        VerificationAnswer answer = CreateAnswer(code);
        return () => _verifier.Verify(answer, _connection, now);
    }

    private static VerificationAnswer CreateAnswer(string code)
    {
        return new VerificationAnswer(FakeSessionTokenGenerator.Token, code);
    }

    private static void RecordFailedLogins(Account account, int failureCount)
    {
        for (int failureIndex = 0; failureIndex < failureCount; failureIndex++)
        {
            account.RecordFailedLogin(_now);
        }
    }
}
