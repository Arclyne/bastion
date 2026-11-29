using System;

namespace Bastion.Domain.Accounts;

public class Account
{
    private const string DefaultPreferredLanguage = "en";

    public Account(string nickname, string email)
        : this()
    {
        ArgumentNullException.ThrowIfNull(nickname);
        ArgumentNullException.ThrowIfNull(email);

        Nickname = nickname;
        Email = email;
        AccountType = AccountType.Registered;
        AccountStatus = AccountStatus.Pending;
    }

    private Account()
    {
        Nickname = string.Empty;
        PreferredLanguage = DefaultPreferredLanguage;
        FriendCode = string.Empty;
    }

    private Account(string guestNickname)
        : this()
    {
        Nickname = guestNickname;
        AccountType = AccountType.Guest;
        AccountStatus = AccountStatus.Active;
    }

    public int AccountId { get; private set; }

    public AccountType AccountType { get; private set; }

    public AccountStatus AccountStatus { get; private set; }

    public string Nickname { get; private set; }

    public string? Email { get; private set; }

    public byte[]? PasswordHash { get; private set; }

    public byte[]? PasswordSalt { get; private set; }

    public string PreferredLanguage { get; private set; }

    public byte FailedLoginCount { get; private set; }

    public DateTime? LastFailedLoginAt { get; private set; }

    public DateTime? LockedUntil { get; private set; }

    public bool IsTwoFactorEnabled { get; private set; }

    public byte[]? TwoFactorSecret { get; private set; }

    public long? LastTwoFactorTimeStep { get; private set; }

    public string FriendCode { get; private set; }

    public DateTime? LastSeenAt { get; private set; }

    public static Account CreateGuest(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        return new Account(nickname);
    }

    public bool HasPassword()
    {
        return PasswordHash is not null && PasswordSalt is not null;
    }

    public void ChangePassword(byte[] hash, byte[] salt)
    {
        ArgumentNullException.ThrowIfNull(hash);
        ArgumentNullException.ThrowIfNull(salt);

        PasswordHash = hash;
        PasswordSalt = salt;
    }

    public void Activate()
    {
        if (AccountStatus != AccountStatus.Pending)
        {
            throw new InvalidOperationException("Only a pending account can be activated.");
        }

        AccountStatus = AccountStatus.Active;
    }

    public bool IsLockedAt(DateTime now)
    {
        DateTime lockEnd = GetLockEnd(now);
        return lockEnd > now;
    }

    public int GetRemainingLockMinutes(DateTime now)
    {
        DateTime lockEnd = GetLockEnd(now);
        TimeSpan remainingLock = lockEnd - now;
        double roundedUpMinutes = Math.Ceiling(remainingLock.TotalMinutes);
        int remainingMinutes = (int)roundedUpMinutes;
        return remainingMinutes;
    }

    public void RecordFailedLogin(DateTime now)
    {
        if (HasResetPeriodPassed(now))
        {
            FailedLoginCount = 0;
        }

        if (FailedLoginCount < byte.MaxValue)
        {
            FailedLoginCount++;
        }

        LastFailedLoginAt = now;
        TimeSpan lockDuration = LockoutPolicy.GetLockDuration(FailedLoginCount);
        if (lockDuration > TimeSpan.Zero)
        {
            LockedUntil = now + lockDuration;
        }
    }

    public void RecordSuccessfulLogin()
    {
        FailedLoginCount = 0;
        LastFailedLoginAt = null;
        LockedUntil = null;
    }

    public void RecordLastSeen(DateTime now)
    {
        LastSeenAt = now;
    }

    public void StartTwoFactorSetup(byte[] storedSecret)
    {
        ArgumentNullException.ThrowIfNull(storedSecret);
        if (IsTwoFactorEnabled)
        {
            throw new InvalidOperationException("The second factor is already enabled.");
        }

        TwoFactorSecret = storedSecret;
    }

    public void EnableTwoFactor()
    {
        if (TwoFactorSecret is null)
        {
            throw new InvalidOperationException("The second factor has no key to enable.");
        }

        IsTwoFactorEnabled = true;
    }

    public void CancelTwoFactorSetup()
    {
        if (IsTwoFactorEnabled)
        {
            return;
        }

        TwoFactorSecret = null;
    }

    public void DisableTwoFactor()
    {
        IsTwoFactorEnabled = false;
        TwoFactorSecret = null;
        LastTwoFactorTimeStep = null;
    }

    public byte[] GetTwoFactorSecret()
    {
        if (TwoFactorSecret is null)
        {
            throw new InvalidOperationException("The account has no second-factor key.");
        }

        return TwoFactorSecret;
    }

    public bool IsTimeStepUsed(long timeStep)
    {
        if (LastTwoFactorTimeStep is not long lastTimeStep)
        {
            return false;
        }

        return timeStep <= lastTimeStep;
    }

    public void RecordTwoFactorStep(long timeStep)
    {
        if (IsTimeStepUsed(timeStep))
        {
            throw new InvalidOperationException("The accepted second-factor step can only move forward.");
        }

        LastTwoFactorTimeStep = timeStep;
    }

    private DateTime GetLockEnd(DateTime now)
    {
        if (LockedUntil is DateTime lockedUntil && lockedUntil > now)
        {
            return lockedUntil;
        }

        return now;
    }

    private bool HasResetPeriodPassed(DateTime now)
    {
        if (LastFailedLoginAt is not DateTime lastFailure)
        {
            return false;
        }

        TimeSpan timeSinceLastFailure = now - lastFailure;
        return timeSinceLastFailure >= LockoutPolicy.FailedLoginCountResetPeriod;
    }
}
