using System;
using Bastion.Domain.Accounts;
using Xunit;

namespace Bastion.Domain.Tests.Accounts;

public sealed class TestVerificationCode
{
    private const int AccountId = 4;
    private const int VerificationMinutes = 5;
    private const int OneAttemptLeft = 1;
    private const int SecondsBeforeStepExpiry = 1;

    private static readonly DateTime _issuedAt = new(2026, 11, 27, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _expiresAt = _issuedAt.AddMinutes(VerificationMinutes);

    private static readonly DateTime _registrationExpiresAt =
        _issuedAt.Add(VerificationCodePolicy.RegistrationValidity);

    private static readonly byte[] _codeHash = [1, 2, 3];
    private static readonly byte[] _otherCodeHash = [3, 2, 1];

    [Fact]
    public void RecordFailedAttempt_SecondFailure_LeavesOneAttempt()
    {
        VerificationCode code = CreateCode();
        code.RecordFailedAttempt();

        code.RecordFailedAttempt();

        Assert.Equal(OneAttemptLeft, code.GetRemainingAttempts());
    }

    [Fact]
    public void RecordFailedAttempt_ThirdFailure_InvalidatesTheCode()
    {
        VerificationCode code = CreateCode();
        code.RecordFailedAttempt();
        code.RecordFailedAttempt();

        code.RecordFailedAttempt();

        Assert.Equal(VerificationStatus.Invalidated, code.Status);
    }

    [Fact]
    public void IsUsableAt_ExpiryMoment_ReturnsFalse()
    {
        VerificationCode code = CreateCode();

        bool isUsable = code.IsUsableAt(_expiresAt);

        Assert.False(isUsable);
    }

    [Fact]
    public void MarkUsed_InvalidatedCode_ThrowsInvalidOperationException()
    {
        VerificationCode code = CreateCode();
        code.Invalidate();

        Action markUsed = code.MarkUsed;

        Assert.Throws<InvalidOperationException>(markUsed);
    }

    [Fact]
    public void Invalidate_UsedCode_ThrowsInvalidOperationException()
    {
        VerificationCode code = CreateCode();
        code.MarkUsed();

        Action invalidate = code.Invalidate;

        Assert.Throws<InvalidOperationException>(invalidate);
    }

    [Fact]
    public void Constructor_ExpiryBeforeIssue_ThrowsArgumentOutOfRangeException()
    {
        Func<VerificationCode> createCode = () => new VerificationCode(
            AccountId,
            VerificationPurpose.TwoFactor,
            _codeHash,
            _expiresAt,
            _issuedAt);

        Assert.Throws<ArgumentOutOfRangeException>(createCode);
    }

    [Fact]
    public void IssueForRegistration_AnyMoment_ExpiresAfterRegistrationValidity()
    {
        var code = VerificationCode.IssueForRegistration(AccountId, _codeHash, _issuedAt);

        Assert.Equal(_registrationExpiresAt, code.ExpiresAt);
    }

    [Fact]
    public void IssueForRegistration_AnyMoment_HasRegistrationPurpose()
    {
        var code = VerificationCode.IssueForRegistration(AccountId, _codeHash, _issuedAt);

        Assert.Equal(VerificationPurpose.Registration, code.Purpose);
    }

    [Fact]
    public void IsCodeHashCorrect_SameHash_ReturnsTrue()
    {
        VerificationCode code = IssueRegistrationCode();

        bool isCodeHashCorrect = code.IsCodeHashCorrect(_codeHash);

        Assert.True(isCodeHashCorrect);
    }

    [Fact]
    public void IsCodeHashCorrect_OtherHash_ReturnsFalse()
    {
        VerificationCode code = IssueRegistrationCode();

        bool isCodeHashCorrect = code.IsCodeHashCorrect(_otherCodeHash);

        Assert.False(isCodeHashCorrect);
    }

    [Fact]
    public void IsExpiredAt_AtExpiry_ReturnsTrue()
    {
        VerificationCode code = IssueRegistrationCode();

        bool isExpired = code.IsExpiredAt(_registrationExpiresAt);

        Assert.True(isExpired);
    }

    [Fact]
    public void IsExpiredAt_WhenIssued_ReturnsFalse()
    {
        VerificationCode code = IssueRegistrationCode();

        bool isExpired = code.IsExpiredAt(_issuedAt);

        Assert.False(isExpired);
    }

    [Fact]
    public void RecordFailedAttempt_SecondFailure_StaysPending()
    {
        VerificationCode code = IssueRegistrationCode();
        code.RecordFailedAttempt();

        code.RecordFailedAttempt();

        Assert.Equal(VerificationStatus.Pending, code.Status);
    }

    [Fact]
    public void MarkUsed_Pending_MarksUsed()
    {
        VerificationCode code = IssueRegistrationCode();

        code.MarkUsed();

        Assert.Equal(VerificationStatus.Used, code.Status);
    }

    [Fact]
    public void MarkUsed_AlreadyUsed_ThrowsInvalidOperationException()
    {
        VerificationCode code = IssueRegistrationCode();
        code.MarkUsed();

        Action markUsed = code.MarkUsed;

        Assert.Throws<InvalidOperationException>(markUsed);
    }

    [Fact]
    public void Invalidate_Pending_Invalidates()
    {
        VerificationCode code = IssueRegistrationCode();

        code.Invalidate();

        Assert.Equal(VerificationStatus.Invalidated, code.Status);
    }

    [Fact]
    public void IssueEmailCode_OpenStep_KeepsTheAccountAndExpiryOfTheStep()
    {
        VerificationCode twoFactorStep = CreateCode();
        (int AccountId, DateTime ExpiresAt) expectedLink = (AccountId, _expiresAt);

        var emailCode = VerificationCode.IssueEmailCode(twoFactorStep, _otherCodeHash, _issuedAt);

        (int AccountId, DateTime ExpiresAt) link = (emailCode.AccountId, emailCode.ExpiresAt);
        Assert.Equal(expectedLink, link);
    }

    [Fact]
    public void IssueEmailCode_OpenStep_HasEmailCodePurpose()
    {
        VerificationCode twoFactorStep = CreateCode();

        var emailCode = VerificationCode.IssueEmailCode(twoFactorStep, _otherCodeHash, _issuedAt);

        Assert.Equal(VerificationPurpose.EmailCode, emailCode.Purpose);
    }

    [Fact]
    public void IssueEmailCode_OpenStep_StoresTheNewCodeHash()
    {
        VerificationCode twoFactorStep = CreateCode();

        var emailCode = VerificationCode.IssueEmailCode(twoFactorStep, _otherCodeHash, _issuedAt);

        Assert.Equal(_otherCodeHash, emailCode.CodeHash);
    }

    [Fact]
    public void IssueEmailCode_OneSecondBeforeStepExpiry_LastsFromThenUntilTheStepExpires()
    {
        VerificationCode twoFactorStep = CreateCode();
        DateTime lastSecond = _expiresAt.AddSeconds(-SecondsBeforeStepExpiry);
        (DateTime IssuedAt, DateTime ExpiresAt) expectedLifetime = (lastSecond, _expiresAt);

        var emailCode = VerificationCode.IssueEmailCode(twoFactorStep, _otherCodeHash, lastSecond);

        (DateTime IssuedAt, DateTime ExpiresAt) lifetime = (emailCode.IssuedAt, emailCode.ExpiresAt);
        Assert.Equal(expectedLifetime, lifetime);
    }

    [Fact]
    public void IssueEmailCode_AtStepExpiry_ThrowsArgumentException()
    {
        VerificationCode twoFactorStep = CreateCode();

        Func<VerificationCode> issueEmailCode =
            () => VerificationCode.IssueEmailCode(twoFactorStep, _otherCodeHash, _expiresAt);

        Assert.Throws<ArgumentException>(issueEmailCode);
    }

    [Fact]
    public void IssueEmailCode_UsedStep_ThrowsArgumentException()
    {
        VerificationCode twoFactorStep = CreateCode();
        twoFactorStep.MarkUsed();

        Func<VerificationCode> issueEmailCode =
            () => VerificationCode.IssueEmailCode(twoFactorStep, _otherCodeHash, _issuedAt);

        Assert.Throws<ArgumentException>(issueEmailCode);
    }

    [Fact]
    public void IssueEmailCode_InvalidatedStep_ThrowsArgumentException()
    {
        VerificationCode twoFactorStep = CreateCode();
        twoFactorStep.Invalidate();

        Func<VerificationCode> issueEmailCode =
            () => VerificationCode.IssueEmailCode(twoFactorStep, _otherCodeHash, _issuedAt);

        Assert.Throws<ArgumentException>(issueEmailCode);
    }

    [Theory]
    [InlineData(VerificationPurpose.Registration)]
    [InlineData(VerificationPurpose.EmailCode)]
    public void IssueEmailCode_CodeOfAnotherPurpose_ThrowsArgumentException(VerificationPurpose purpose)
    {
        VerificationCode otherCode = CreateCode(purpose);

        Func<VerificationCode> issueEmailCode =
            () => VerificationCode.IssueEmailCode(otherCode, _otherCodeHash, _issuedAt);

        Assert.Throws<ArgumentException>(issueEmailCode);
    }

    [Fact]
    public void IssueEmailCode_NoStep_ThrowsArgumentNullException()
    {
        Func<VerificationCode> issueEmailCode = () => VerificationCode.IssueEmailCode(null!, _otherCodeHash, _issuedAt);

        Assert.Throws<ArgumentNullException>(issueEmailCode);
    }

    [Fact]
    public void IssueEmailCode_NoCodeHash_ThrowsArgumentNullException()
    {
        VerificationCode twoFactorStep = CreateCode();

        Func<VerificationCode> issueEmailCode = () => VerificationCode.IssueEmailCode(twoFactorStep, null!, _issuedAt);

        Assert.Throws<ArgumentNullException>(issueEmailCode);
    }

    private static VerificationCode CreateCode()
    {
        return CreateCode(VerificationPurpose.TwoFactor);
    }

    private static VerificationCode CreateCode(VerificationPurpose purpose)
    {
        return new VerificationCode(AccountId, purpose, _codeHash, _issuedAt, _expiresAt);
    }

    private static VerificationCode IssueRegistrationCode()
    {
        return VerificationCode.IssueForRegistration(AccountId, _codeHash, _issuedAt);
    }
}
