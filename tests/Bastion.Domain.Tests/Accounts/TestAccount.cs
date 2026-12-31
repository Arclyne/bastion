using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Moderation;
using Bastion.Domain.Profiles;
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
    private const byte OneFailedLogin = 1;
    private const byte NoFailedCodes = 0;
    private const int PartialMinuteSeconds = 30;
    private const int MinutesAfterLockEnds = FirstLockMinutes + 1;
    private const int NoMinutesLeft = 0;
    private const long ConfirmedTimeStep = 58_000_000;
    private const long EarlierTimeStep = ConfirmedTimeStep - 1;
    private const long LaterTimeStep = ConfirmedTimeStep + 1;
    private const int GuestNumber = 4821;
    private const string GuestNickname = "Guest#4821";
    private const string FriendCode = "MRT4KQ";
    private const int MinutesAfterSending = 2;
    private const int ThreeMinutesInSeconds = 180;
    private const int NoSecondsLeft = 0;
    private const int OneSecondLeft = 1;
    private const int HalfSecondMilliseconds = 500;
    private const byte ChosenIconId = 19;
    private const byte NoIconId = 0;
    private const byte IconAfterLast = ProfilePolicy.LastIconId + 1;

    private static readonly DateTime _now = new(2026, 10, 15, 12, 0, 0, DateTimeKind.Utc);
    private static readonly byte[] _storedSecret = [7, 7, 7];
    private static readonly DateOnly _birthDate = new(2010, 6, 15);
    private static readonly Guid _photoGuid = new("0123456789abcdef0123456789abcdef");

    private static readonly TermsAcceptance _terms = new(
        TermsOfUse.CurrentVersion,
        AccountPolicy.SpanishLanguageCode);

    [Fact]
    public void Constructor_NewAccount_StartsWithFirstIcon()
    {
        Account account = CreateActiveAccount();

        Assert.Equal(ProfilePolicy.FirstIconId, account.IconId);
    }

    [Fact]
    public void CreateGuest_NewGuest_StartsWithFirstIcon()
    {
        var guest = Account.CreateGuest(GuestNumber, FriendCode, _now);

        Assert.Equal(ProfilePolicy.FirstIconId, guest.IconId);
    }

    [Fact]
    public void ChangePreferredLanguage_SupportedLanguage_ChangesLanguage()
    {
        Account account = CreateActiveAccount();

        account.ChangePreferredLanguage(AccountPolicy.EnglishLanguageCode);

        Assert.Equal(AccountPolicy.EnglishLanguageCode, account.PreferredLanguage);
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("")]
    public void ChangePreferredLanguage_UnsupportedLanguage_ThrowsArgumentException(string languageCode)
    {
        Account account = CreateActiveAccount();

        Assert.Throws<ArgumentException>(() => account.ChangePreferredLanguage(languageCode));
    }

    [Fact]
    public void ChangeIcon_PredefinedIcon_ChangesIcon()
    {
        Account account = CreateActiveAccount();

        account.ChangeIcon(ChosenIconId);

        Assert.Equal(ChosenIconId, account.IconId);
    }

    [Fact]
    public void ChangeIcon_IconZero_ThrowsArgumentOutOfRangeException()
    {
        Account account = CreateActiveAccount();

        Action changeIcon = () => account.ChangeIcon(NoIconId);

        Assert.Throws<ArgumentOutOfRangeException>(changeIcon);
    }

    [Fact]
    public void ChangeIcon_IconAfterLast_ThrowsArgumentOutOfRangeException()
    {
        Account account = CreateActiveAccount();

        Action changeIcon = () => account.ChangeIcon(IconAfterLast);

        Assert.Throws<ArgumentOutOfRangeException>(changeIcon);
    }

    [Fact]
    public void Activate_ActiveAccount_ThrowsInvalidOperationException()
    {
        Account account = CreateActiveAccount();

        Action activate = account.Activate;

        Assert.Throws<InvalidOperationException>(activate);
    }

    [Fact]
    public void ApplySanction_ChatSanction_KeepsTheAccountActive()
    {
        Account account = CreateActiveAccount();
        var sanction = new Sanction(account.AccountId, SanctionScope.Chat, _now.AddDays(1));

        account.ApplySanction(sanction);

        Assert.Equal(AccountStatus.Active, account.AccountStatus);
    }

    [Fact]
    public void ApplySanction_TemporaryAccountSanction_SuspendsTheAccount()
    {
        Account account = CreateActiveAccount();
        var sanction = new Sanction(account.AccountId, SanctionScope.Account, _now.AddDays(7));

        account.ApplySanction(sanction);

        Assert.Equal(AccountStatus.Suspended, account.AccountStatus);
    }

    [Fact]
    public void ApplySanction_PermanentAccountSanction_BansTheAccount()
    {
        Account account = CreateActiveAccount();
        var sanction = new Sanction(account.AccountId, SanctionScope.Account, null);

        account.ApplySanction(sanction);

        Assert.Equal(AccountStatus.Banned, account.AccountStatus);
    }

    [Fact]
    public void LiftSuspension_ActiveAccount_ThrowsInvalidOperationException()
    {
        Account account = CreateActiveAccount();

        Action liftSuspension = account.LiftSuspension;

        Assert.Throws<InvalidOperationException>(liftSuspension);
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
    public void RecordFailedTwoFactorCode_SecondCode_CountsNoFailedLogin()
    {
        Account account = CreateTwoFactorAccount();
        account.RecordFailedTwoFactorCode(_now);

        bool isFailureCounted = account.RecordFailedTwoFactorCode(_now);

        Assert.False(isFailureCounted);
    }

    [Fact]
    public void RecordFailedTwoFactorCode_ThirdCode_CountsAFailedLogin()
    {
        Account account = CreateTwoFactorAccount();
        account.RecordFailedTwoFactorCode(_now);
        account.RecordFailedTwoFactorCode(_now);

        account.RecordFailedTwoFactorCode(_now);

        Assert.Equal(OneFailedLogin, account.FailedLoginCount);
    }

    [Fact]
    public void RecordFailedTwoFactorCode_AfterResetPeriod_StartsAgain()
    {
        Account account = CreateTwoFactorAccount();
        account.RecordFailedTwoFactorCode(_now);
        account.RecordFailedTwoFactorCode(_now);
        DateTime resetPeriodEnd = _now.Add(LockoutPolicy.FailedLoginCountResetPeriod);

        bool isFailureCounted = account.RecordFailedTwoFactorCode(resetPeriodEnd);

        Assert.False(isFailureCounted);
    }

    [Fact]
    public void RecordTwoFactorStep_AfterTwoFailedCodes_ClearsTheCount()
    {
        Account account = CreateTwoFactorAccount();
        account.RecordFailedTwoFactorCode(_now);
        account.RecordFailedTwoFactorCode(_now);

        account.RecordTwoFactorStep(LaterTimeStep);

        Assert.Equal(NoFailedCodes, account.FailedTwoFactorCodeCount);
    }

    [Fact]
    public void ClearFailedTwoFactorCodes_TwoFailedCodes_StartsTheCountAgain()
    {
        Account account = CreateTwoFactorAccount();
        account.RecordFailedTwoFactorCode(_now);
        account.RecordFailedTwoFactorCode(_now);

        account.ClearFailedTwoFactorCodes();

        Assert.Equal(NoFailedCodes, account.FailedTwoFactorCodeCount);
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
    public void DisableTwoFactor_EnabledAccount_ForgetsTheLastCode()
    {
        Account account = CreateTwoFactorAccount();

        account.DisableTwoFactor();

        Assert.False(account.IsTimeStepUsed(ConfirmedTimeStep));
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
    public void CreateGuest_GuestNumber_CreatesGuestAccount()
    {
        var guest = Account.CreateGuest(GuestNumber, FriendCode, _now);

        Assert.Equal(AccountType.Guest, guest.AccountType);
    }

    [Fact]
    public void CreateGuest_GuestNumber_BuildsGuestNickname()
    {
        var guest = Account.CreateGuest(GuestNumber, FriendCode, _now);

        Assert.Equal(GuestNickname, guest.Nickname);
    }

    [Fact]
    public void CreateGuest_NewGuest_StartsActive()
    {
        var guest = Account.CreateGuest(GuestNumber, FriendCode, _now);

        Assert.Equal(AccountStatus.Active, guest.AccountStatus);
    }

    [Fact]
    public void CreateGuest_NewGuest_HasNoPassword()
    {
        var guest = Account.CreateGuest(GuestNumber, FriendCode, _now);

        Assert.False(guest.HasPassword());
    }

    [Fact]
    public void CreateGuest_NewGuest_HasNoEmail()
    {
        var guest = Account.CreateGuest(GuestNumber, FriendCode, _now);

        Assert.Null(guest.Email);
    }

    [Fact]
    public void CreateGuest_DrawnFriendCode_KeepsFriendCode()
    {
        var guest = Account.CreateGuest(GuestNumber, FriendCode, _now);

        Assert.Equal(FriendCode, guest.FriendCode);
    }

    [Fact]
    public void CreateGuest_EntryTime_RecordsItAsRegistration()
    {
        var guest = Account.CreateGuest(GuestNumber, FriendCode, _now);

        Assert.Equal(_now, guest.RegisteredAt);
    }

    [Fact]
    public void Constructor_NewPlayerAccount_StartsPending()
    {
        NewPlayerAccount registration = CreateNewPlayerAccount(Nickname);

        var account = new Account(registration, _now);

        Assert.Equal(AccountStatus.Pending, account.AccountStatus);
    }

    [Fact]
    public void Constructor_NewPlayerAccount_RecordsTermsAcceptance()
    {
        NewPlayerAccount registration = CreateNewPlayerAccount(Nickname);
        (string? Version, string? Language, DateTime? AcceptedAt) expectedTerms =
            (TermsOfUse.CurrentVersion, AccountPolicy.SpanishLanguageCode, _now);

        var account = new Account(registration, _now);

        (string? Version, string? Language, DateTime? AcceptedAt) terms =
            (account.TermsVersion, account.TermsLanguage, account.TermsAcceptedAt);
        Assert.Equal(expectedTerms, terms);
    }

    [Fact]
    public void GetRemainingResendSeconds_NoCodeSent_ReturnsZero()
    {
        Account account = CreatePendingAccount();

        int remainingSeconds = account.GetRemainingResendSeconds(_now);

        Assert.Equal(NoSecondsLeft, remainingSeconds);
    }

    [Fact]
    public void GetRemainingResendSeconds_TwoMinutesAfterSending_ReturnsThreeMinutes()
    {
        Account account = CreatePendingAccount();
        account.RecordVerificationSent(_now);
        DateTime twoMinutesLater = _now.AddMinutes(MinutesAfterSending);

        int remainingSeconds = account.GetRemainingResendSeconds(twoMinutesLater);

        Assert.Equal(ThreeMinutesInSeconds, remainingSeconds);
    }

    [Fact]
    public void GetRemainingResendSeconds_PartialSecondLeft_RoundsUp()
    {
        Account account = CreatePendingAccount();
        account.RecordVerificationSent(_now);
        DateTime resendAllowedAt = _now.Add(VerificationCodePolicy.ResendInterval);
        DateTime halfSecondBeforeResend = resendAllowedAt.AddMilliseconds(-HalfSecondMilliseconds);

        int remainingSeconds = account.GetRemainingResendSeconds(halfSecondBeforeResend);

        Assert.Equal(OneSecondLeft, remainingSeconds);
    }

    [Fact]
    public void GetRemainingResendSeconds_AtResendInterval_ReturnsZero()
    {
        Account account = CreatePendingAccount();
        account.RecordVerificationSent(_now);
        DateTime resendAllowedAt = _now.Add(VerificationCodePolicy.ResendInterval);

        int remainingSeconds = account.GetRemainingResendSeconds(resendAllowedAt);

        Assert.Equal(NoSecondsLeft, remainingSeconds);
    }

    [Fact]
    public void GetRemainingEmailCodeSeconds_NoCodeSent_ReturnsZero()
    {
        Account account = CreateActiveAccount();

        int remainingSeconds = account.GetRemainingEmailCodeSeconds(_now);

        Assert.Equal(NoSecondsLeft, remainingSeconds);
    }

    [Theory]
    [InlineData(0, 60)]
    [InlineData(30, 30)]
    [InlineData(59, 1)]
    public void GetRemainingEmailCodeSeconds_WithinTheMinute_ReturnsTheSecondsLeft(
        int secondsAfterSending,
        int expectedSeconds)
    {
        Account account = CreateActiveAccount();
        account.RecordVerificationSent(_now);
        DateTime askedAt = _now.AddSeconds(secondsAfterSending);

        int remainingSeconds = account.GetRemainingEmailCodeSeconds(askedAt);

        Assert.Equal(expectedSeconds, remainingSeconds);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(61)]
    [InlineData(300)]
    public void GetRemainingEmailCodeSeconds_MinutePassed_ReturnsZero(int secondsAfterSending)
    {
        Account account = CreateActiveAccount();
        account.RecordVerificationSent(_now);
        DateTime askedAt = _now.AddSeconds(secondsAfterSending);

        int remainingSeconds = account.GetRemainingEmailCodeSeconds(askedAt);

        Assert.Equal(NoSecondsLeft, remainingSeconds);
    }

    [Fact]
    public void RequireEmail_PlayerAccount_ReturnsItsEmail()
    {
        Account account = CreateActiveAccount();

        string email = account.RequireEmail();

        Assert.Equal(Email, email);
    }

    [Fact]
    public void RequireEmail_Guest_ThrowsInvalidOperationException()
    {
        var guest = Account.CreateGuest(GuestNumber, FriendCode, _now);

        Func<string> requireEmail = guest.RequireEmail;

        Assert.Throws<InvalidOperationException>(requireEmail);
    }

    [Fact]
    public void RecordVerificationSent_TimeWithMilliseconds_KeepsWholeSeconds()
    {
        Account account = CreatePendingAccount();
        DateTime withMilliseconds = _now.AddMilliseconds(HalfSecondMilliseconds);

        account.RecordVerificationSent(withMilliseconds);

        Assert.Equal(_now, account.LastVerificationSentAt);
    }

    [Fact]
    public void RevertVerificationSent_EarlierSendTime_RestoresIt()
    {
        Account account = CreatePendingAccount();
        DateTime laterSend = _now.AddMinutes(MinutesAfterSending);
        account.RecordVerificationSent(laterSend);

        account.RevertVerificationSent(_now);

        Assert.Equal(_now, account.LastVerificationSentAt);
    }

    [Fact]
    public void PhotoId_NoPhoto_IsEmpty()
    {
        Account account = CreateActiveAccount();

        Assert.Equal(string.Empty, account.PhotoId);
    }

    [Fact]
    public void PhotoId_ChangedPhoto_IsTheIdOfItsFile()
    {
        Account account = CreateActiveAccount();
        string fileName = ProfilePhotoPolicy.CreateFileName(_photoGuid);
        account.ChangePhoto(fileName);

        Assert.Equal(ProfilePhotoPolicy.ToPhotoId(fileName), account.PhotoId);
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
        Account account = CreatePendingAccount();
        account.Activate();
        return account;
    }

    private static Account CreatePendingAccount()
    {
        NewPlayerAccount registration = CreateNewPlayerAccount(Nickname);
        return new Account(registration, _now);
    }

    private static NewPlayerAccount CreateNewPlayerAccount(string nickname)
    {
        return new NewPlayerAccount
        {
            Nickname = nickname,
            Email = Email,
            BirthDate = _birthDate,
            PreferredLanguage = AccountPolicy.SpanishLanguageCode,
            FriendCode = FriendCode,
            Terms = _terms,
        };
    }

    private static void RecordFailures(Account account, int failureCount)
    {
        for (int failureIndex = 0; failureIndex < failureCount; failureIndex++)
        {
            account.RecordFailedLogin(_now);
        }
    }
}
