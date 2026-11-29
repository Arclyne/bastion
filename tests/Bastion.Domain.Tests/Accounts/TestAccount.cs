using System;
using Bastion.Domain.Accounts;
using Xunit;

namespace Bastion.Domain.Tests.Accounts;

public sealed class TestAccount
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";
    private const int FailuresBelowLock = 2;
    private const int FailuresThatLock = 3;
    private const int FirstLockMinutes = 5;
    private const int HoursPastResetPeriod = 1;
    private const byte FailuresAfterReset = 1;
    private const int PartialMinuteSeconds = 30;
    private const int MinutesAfterLockEnds = FirstLockMinutes + 1;
    private const int NoMinutesLeft = 0;
    private const long ConfirmedTimeStep = 58_000_000;
    private const long EarlierTimeStep = ConfirmedTimeStep - 1;
    private const long LaterTimeStep = ConfirmedTimeStep + 1;
    private const string GuestNickname = "guest_4821";

    private static readonly DateTime _now = new DateTime(2026, 10, 15, 12, 0, 0, DateTimeKind.Utc);
    private static readonly byte[] _storedSecret = [7, 7, 7];

    [Fact]
    public void Activate_ActiveAccount_ThrowsInvalidOperationException()
    {
        Account account = CreateActiveAccount();

        Action activate = account.Activate;

        Assert.Throws<InvalidOperationException>(activate);
    }

    [Fact]
    public void RecordFailedLogin_TwoFailures_DoesNotLock()
    {
        Account account = CreateActiveAccount();
        account.RecordFailedLogin(_now);

        account.RecordFailedLogin(_now);

        bool isLocked = account.IsLockedAt(_now);
        Assert.False(isLocked);
    }

    [Fact]
    public void RecordFailedLogin_ThirdFailure_LocksForFiveMinutes()
    {
        Account account = CreateActiveAccount();
        RecordFailures(account, FailuresBelowLock);
        DateTime expectedLockEnd = _now.AddMinutes(FirstLockMinutes);

        account.RecordFailedLogin(_now);

        Assert.Equal(expectedLockEnd, account.LockedUntil);
    }

    [Fact]
    public void RecordFailedLogin_AfterResetPeriod_RestartsCounter()
    {
        Account account = CreateActiveAccount();
        RecordFailures(account, FailuresBelowLock);
        DateTime resetPeriodEnd = _now.Add(LockoutPolicy.FailedLoginCountResetPeriod);
        DateTime afterResetPeriod = resetPeriodEnd.AddHours(HoursPastResetPeriod);

        account.RecordFailedLogin(afterResetPeriod);

        Assert.Equal(FailuresAfterReset, account.FailedLoginCount);
    }

    [Fact]
    public void RecordSuccessfulLogin_LockedAccount_RemovesLock()
    {
        Account account = CreateLockedAccount();

        account.RecordSuccessfulLogin();

        bool isLocked = account.IsLockedAt(_now);
        Assert.False(isLocked);
    }

    [Fact]
    public void GetRemainingLockMinutes_PartialMinuteLeft_RoundsUp()
    {
        Account account = CreateLockedAccount();
        DateTime partialMinuteLater = _now.AddSeconds(PartialMinuteSeconds);

        int remainingMinutes = account.GetRemainingLockMinutes(partialMinuteLater);

        Assert.Equal(FirstLockMinutes, remainingMinutes);
    }

    [Fact]
    public void GetRemainingLockMinutes_LockExpired_ReturnsZero()
    {
        Account account = CreateLockedAccount();
        DateTime afterLockEnds = _now.AddMinutes(MinutesAfterLockEnds);

        int remainingMinutes = account.GetRemainingLockMinutes(afterLockEnds);

        Assert.Equal(NoMinutesLeft, remainingMinutes);
    }

    [Fact]
    public void RecordLastSeen_AnyMoment_StoresMoment()
    {
        Account account = CreateActiveAccount();

        account.RecordLastSeen(_now);

        Assert.Equal(_now, account.LastSeenAt);
    }

    [Fact]
    public void IsTimeStepUsed_EarlierStep_ReturnsTrue()
    {
        Account account = CreateTwoFactorAccount();

        bool isUsed = account.IsTimeStepUsed(EarlierTimeStep);

        Assert.True(isUsed);
    }

    [Fact]
    public void IsTimeStepUsed_LaterStep_ReturnsFalse()
    {
        Account account = CreateTwoFactorAccount();

        bool isUsed = account.IsTimeStepUsed(LaterTimeStep);

        Assert.False(isUsed);
    }

    [Fact]
    public void EnableTwoFactor_WithoutKey_ThrowsInvalidOperationException()
    {
        Account account = CreateActiveAccount();

        Action enableTwoFactor = account.EnableTwoFactor;

        Assert.Throws<InvalidOperationException>(enableTwoFactor);
    }

    [Fact]
    public void DisableTwoFactor_EnabledAccount_RemovesTheKey()
    {
        Account account = CreateTwoFactorAccount();

        account.DisableTwoFactor();

        Assert.Null(account.TwoFactorSecret);
    }

    [Fact]
    public void RecordTwoFactorStep_EarlierStep_ThrowsInvalidOperationException()
    {
        Account account = CreateTwoFactorAccount();

        Action recordStep = () => account.RecordTwoFactorStep(EarlierTimeStep);

        Assert.Throws<InvalidOperationException>(recordStep);
    }

    [Fact]
    public void StartTwoFactorSetup_EnabledAccount_ThrowsInvalidOperationException()
    {
        Account account = CreateTwoFactorAccount();

        Action startSetup = () => account.StartTwoFactorSetup(_storedSecret);

        Assert.Throws<InvalidOperationException>(startSetup);
    }

    [Fact]
    public void CancelTwoFactorSetup_EnabledAccount_KeepsTheKey()
    {
        Account account = CreateTwoFactorAccount();

        account.CancelTwoFactorSetup();

        Assert.Same(_storedSecret, account.TwoFactorSecret);
    }

    [Fact]
    public void CreateGuest_AnyNickname_CreatesGuestAccount()
    {
        var guest = Account.CreateGuest(GuestNickname);

        Assert.Equal(AccountType.Guest, guest.AccountType);
    }

    private static Account CreateTwoFactorAccount()
    {
        Account account = CreateActiveAccount();
        account.StartTwoFactorSetup(_storedSecret);
        account.RecordTwoFactorStep(ConfirmedTimeStep);
        account.EnableTwoFactor();
        return account;
    }

    private static Account CreateLockedAccount()
    {
        Account account = CreateActiveAccount();
        RecordFailures(account, FailuresThatLock);
        return account;
    }

    private static Account CreateActiveAccount()
    {
        var account = new Account(Nickname, Email);
        account.Activate();
        return account;
    }

    private static void RecordFailures(Account account, int failureCount)
    {
        for (int failureIndex = 0; failureIndex < failureCount; failureIndex++)
        {
            account.RecordFailedLogin(_now);
        }
    }
}
