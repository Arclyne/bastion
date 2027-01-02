using System;
using System.Security.Cryptography;

namespace Bastion.Domain.Accounts;

public class VerificationCode
{
    public const byte MaximumAttempts = 3;

    public VerificationCode(
        int accountId,
        VerificationPurpose purpose,
        byte[] codeHash,
        DateTime issuedAt,
        DateTime expiresAt)
    {
        ArgumentNullException.ThrowIfNull(codeHash);
        if (expiresAt <= issuedAt)
        {
            throw new ArgumentOutOfRangeException(nameof(expiresAt), expiresAt, "A code must expire after it is issued.");
        }

        AccountId = accountId;
        Purpose = purpose;
        CodeHash = codeHash;
        IssuedAt = issuedAt;
        ExpiresAt = expiresAt;
        Status = VerificationStatus.Pending;
    }

    private VerificationCode()
    {
        CodeHash = [];
    }

    public int VerificationCodeId { get; private set; }

    public int AccountId { get; private set; }

    public VerificationPurpose Purpose { get; private set; }

    public byte[] CodeHash { get; private set; }

    public DateTime IssuedAt { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    public byte Attempts { get; private set; }

    public VerificationStatus Status { get; private set; }

    public static VerificationCode IssueForRegistration(int accountId, byte[] codeHash, DateTime issuedAt)
    {
        ArgumentNullException.ThrowIfNull(codeHash);

        DateTime expiresAt = issuedAt + VerificationCodePolicy.RegistrationValidity;
        return new VerificationCode(accountId, VerificationPurpose.Registration, codeHash, issuedAt, expiresAt);
    }

    public static VerificationCode IssueEmailCode(VerificationCode twoFactorStep, byte[] codeHash, DateTime issuedAt)
    {
        ArgumentNullException.ThrowIfNull(twoFactorStep);
        ArgumentNullException.ThrowIfNull(codeHash);

        bool isOpenStep = twoFactorStep.Purpose == VerificationPurpose.TwoFactor && twoFactorStep.IsUsableAt(issuedAt);
        if (!isOpenStep)
        {
            throw new ArgumentException("An email code needs an open second factor step.", nameof(twoFactorStep));
        }

        var emailCode = new VerificationCode(
            twoFactorStep.AccountId,
            VerificationPurpose.EmailCode,
            codeHash,
            issuedAt,
            twoFactorStep.ExpiresAt);
        return emailCode;
    }

    public bool IsUsableAt(DateTime now)
    {
        bool isPending = Status == VerificationStatus.Pending;
        return isPending && ExpiresAt > now;
    }

    public bool IsCodeHashCorrect(byte[] enteredCodeHash)
    {
        ArgumentNullException.ThrowIfNull(enteredCodeHash);

        return CryptographicOperations.FixedTimeEquals(CodeHash, enteredCodeHash);
    }

    public bool IsExpiredAt(DateTime now)
    {
        return now >= ExpiresAt;
    }

    public int GetRemainingAttempts()
    {
        int remainingAttempts = MaximumAttempts - Attempts;
        return remainingAttempts;
    }

    public void RecordFailedAttempt()
    {
        if (Status != VerificationStatus.Pending)
        {
            throw new InvalidOperationException("Only a pending code can count a failed attempt.");
        }

        Attempts++;
        if (Attempts >= MaximumAttempts)
        {
            Status = VerificationStatus.Invalidated;
        }
    }

    public void MarkUsed()
    {
        if (Status != VerificationStatus.Pending)
        {
            throw new InvalidOperationException("Only a pending code can be used.");
        }

        Status = VerificationStatus.Used;
    }

    public void Invalidate()
    {
        if (Status != VerificationStatus.Pending)
        {
            throw new InvalidOperationException("Only a pending code can be invalidated.");
        }

        Status = VerificationStatus.Invalidated;
    }
}
