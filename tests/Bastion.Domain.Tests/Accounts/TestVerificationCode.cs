using System;
using Bastion.Domain.Accounts;
using Xunit;

namespace Bastion.Domain.Tests.Accounts;

public sealed class TestVerificationCode
{
    private const int AccountId = 4;
    private const int VerificationMinutes = 5;
    private const int OneAttemptLeft = 1;

    private static readonly DateTime _issuedAt = new DateTime(2026, 11, 27, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _expiresAt = _issuedAt.AddMinutes(VerificationMinutes);
    private static readonly byte[] _codeHash = [1, 2, 3];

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
        Action createTicket = () => new VerificationTicket(_codeHash, _expiresAt, _issuedAt);

        Assert.Throws<ArgumentOutOfRangeException>(createTicket);
    }

    private static VerificationCode CreateCode()
    {
        var ticket = new VerificationTicket(_codeHash, _issuedAt, _expiresAt);
        return new VerificationCode(AccountId, VerificationPurpose.TwoFactor, ticket);
    }
}
