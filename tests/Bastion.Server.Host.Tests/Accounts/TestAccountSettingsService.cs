using System;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Accounts.Settings;
using Bastion.Contracts.Sessions;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.Languages;
using Bastion.Server.Application.Accounts.Passwords;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Accounts;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bastion.Server.Host.Tests.Accounts;

public sealed class TestAccountSettingsService
{
    private const string SessionToken = "open-session-token";
    private const string CurrentPassword = "Secret#2026";
    private const string NewPassword = "Walls#2027";
    private const string CallerAddressOutsideCall = "0.0.0.0";
    private const int LockMinutes = 15;
    private const int TwoClosedSessions = 2;
    private const int TwoTries = 2;
    private const string LanguageCode = "en";
    private const string UnsupportedLanguageCode = "fr";
    private const PasswordChangeRejection UnknownRejection = (PasswordChangeRejection)99;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new(CallerAddressOutsideCall, string.Empty, string.Empty);
    private static readonly SessionAttempt _sessionAttempt = new(SessionToken, _connection, _now);
    private static readonly PasswordChangeForm _form = new()
    {
        CurrentPassword = CurrentPassword,
        NewPassword = NewPassword,
    };

    private readonly IPasswordChangeService _passwordChangeService = Substitute.For<IPasswordChangeService>();
    private readonly IPreferredLanguageService _preferredLanguageService = Substitute.For<IPreferredLanguageService>();
    private readonly ILogoutService _logoutService = Substitute.For<ILogoutService>();
    private readonly AccountSettingsService _accountSettingsService;

    public TestAccountSettingsService()
    {
        var clock = new FixedTimeProvider(_now);
        var changeRetry = new ConcurrentChangeRetry(Substitute.For<IUnitOfWork>());
        _accountSettingsService = new AccountSettingsService(
            _passwordChangeService,
            _preferredLanguageService,
            _logoutService,
            changeRetry,
            clock);
    }

    public static TheoryData<PasswordChangeRejection, PasswordChangeRejectionReason> Rejections => new()
    {
        { PasswordChangeRejection.WrongPassword, PasswordChangeRejectionReason.WrongPassword },
        { PasswordChangeRejection.SamePassword, PasswordChangeRejectionReason.SamePassword },
        { PasswordChangeRejection.PolicyNotMet, PasswordChangeRejectionReason.PolicyNotMet },
        { PasswordChangeRejection.GuestAccount, PasswordChangeRejectionReason.GuestAccount },
    };

    [Fact]
    public void ChangePassword_Form_AsksWithSameAttemptAndPasswords()
    {
        var expectedChange = new PasswordChange(CurrentPassword, NewPassword);

        _accountSettingsService.ChangePassword(SessionToken, _form);

        _passwordChangeService.Received(1).ChangePassword(_sessionAttempt, expectedChange);
    }

    [Fact]
    public void ChangePassword_FormWithoutPasswords_AsksWithEmptyPasswords()
    {
        var form = new PasswordChangeForm();
        var expectedChange = new PasswordChange(string.Empty, string.Empty);

        _accountSettingsService.ChangePassword(SessionToken, form);

        _passwordChangeService.Received(1).ChangePassword(Arg.Any<SessionAttempt>(), expectedChange);
    }

    [Fact]
    public void ChangePassword_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action changePassword = () => _accountSettingsService.ChangePassword(null, _form);

        Assert.Throws<FaultException<InvalidSessionFault>>(changePassword);
    }

    [Fact]
    public void ChangePassword_NullForm_ThrowsPolicyNotMetRejection()
    {
        Action changePassword = () => _accountSettingsService.ChangePassword(SessionToken, null);

        Assert.Equal(PasswordChangeRejectionReason.PolicyNotMet, RecordRejectionReason(changePassword));
    }

    [Fact]
    public void ChangePassword_InvalidSession_ThrowsInvalidSessionFault()
    {
        _passwordChangeService.ChangePassword(default!, default!).ThrowsForAnyArgs(new InvalidSessionException());

        Action changePassword = () => _accountSettingsService.ChangePassword(SessionToken, _form);

        Assert.Throws<FaultException<InvalidSessionFault>>(changePassword);
    }

    [Theory]
    [MemberData(nameof(Rejections))]
    public void ChangePassword_Rejected_ThrowsSameRejection(
        PasswordChangeRejection rejection,
        PasswordChangeRejectionReason expectedReason)
    {
        _passwordChangeService.ChangePassword(default!, default!)
            .ThrowsForAnyArgs(new PasswordChangeRejectedException(rejection));

        Action changePassword = () => _accountSettingsService.ChangePassword(SessionToken, _form);

        Assert.Equal(expectedReason, RecordRejectionReason(changePassword));
    }

    [Fact]
    public void ChangePassword_UnknownRejection_ThrowsArgumentOutOfRangeException()
    {
        _passwordChangeService.ChangePassword(default!, default!)
            .ThrowsForAnyArgs(new PasswordChangeRejectedException(UnknownRejection));

        Action changePassword = () => _accountSettingsService.ChangePassword(SessionToken, _form);

        Assert.Throws<ArgumentOutOfRangeException>(changePassword);
    }

    [Fact]
    public void ChangePassword_AccountRestricted_ThrowsAccountRestrictedFault()
    {
        _passwordChangeService.ChangePassword(default!, default!)
            .ThrowsForAnyArgs(new AccountRestrictedException(AccountRestriction.Locked, LockMinutes));

        Action changePassword = () => _accountSettingsService.ChangePassword(SessionToken, _form);

        Assert.Throws<FaultException<AccountRestrictedFault>>(changePassword);
    }

    [Fact]
    public void ChangePassword_DatabaseFailure_LeavesFailureToFaultHandler()
    {
        _passwordChangeService.ChangePassword(default!, default!).ThrowsForAnyArgs(new FakeDbException());

        Action changePassword = () => _accountSettingsService.ChangePassword(SessionToken, _form);

        Assert.Throws<FakeDbException>(changePassword);
    }

    [Fact]
    public void ChangePassword_ConcurrentChange_TriesOnceMore()
    {
        _passwordChangeService.ChangePassword(default!, default!)
            .ReturnsForAnyArgs(_ => throw new ConcurrentChangeException(), _ => TwoClosedSessions);

        _accountSettingsService.ChangePassword(SessionToken, _form);

        _passwordChangeService.ReceivedWithAnyArgs(TwoTries).ChangePassword(default!, default!);
    }

    [Fact]
    public void ChangePassword_TwoConcurrentChanges_ThrowsUntypedFault()
    {
        _passwordChangeService.ChangePassword(default!, default!).ThrowsForAnyArgs(new ConcurrentChangeException());

        Action changePassword = () => _accountSettingsService.ChangePassword(SessionToken, _form);

        Assert.Throws<FaultException>(changePassword);
    }

    [Fact]
    public void ChangePassword_ClosedSessions_ReturnsSameCount()
    {
        _passwordChangeService.ChangePassword(default!, default!).ReturnsForAnyArgs(TwoClosedSessions);

        int closedSessionCount = _accountSettingsService.ChangePassword(SessionToken, _form);

        Assert.Equal(TwoClosedSessions, closedSessionCount);
    }

    [Fact]
    public void ChangePreferredLanguage_LanguageCode_AsksWithSameAttemptAndCode()
    {
        _accountSettingsService.ChangePreferredLanguage(SessionToken, LanguageCode);

        _preferredLanguageService.Received(1).ChangePreferredLanguage(_sessionAttempt, LanguageCode);
    }

    [Fact]
    public void ChangePreferredLanguage_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action changeLanguage = () => _accountSettingsService.ChangePreferredLanguage(null, LanguageCode);

        Assert.Throws<FaultException<InvalidSessionFault>>(changeLanguage);
    }

    [Fact]
    public void ChangePreferredLanguage_NullLanguageCode_ThrowsUnsupportedLanguageFault()
    {
        Action changeLanguage = () => _accountSettingsService.ChangePreferredLanguage(SessionToken, null);

        Assert.Throws<FaultException<UnsupportedLanguageFault>>(changeLanguage);
    }

    [Fact]
    public void ChangePreferredLanguage_InvalidSession_ThrowsInvalidSessionFault()
    {
        _preferredLanguageService.WhenForAnyArgs(service => service.ChangePreferredLanguage(default!, default!))
            .Throw(new InvalidSessionException());

        Action changeLanguage = () => _accountSettingsService.ChangePreferredLanguage(SessionToken, LanguageCode);

        Assert.Throws<FaultException<InvalidSessionFault>>(changeLanguage);
    }

    [Fact]
    public void ChangePreferredLanguage_UnsupportedLanguage_ThrowsUnsupportedLanguageFault()
    {
        _preferredLanguageService.WhenForAnyArgs(service => service.ChangePreferredLanguage(default!, default!))
            .Throw(new UnsupportedLanguageException(UnsupportedLanguageCode));

        Action changeLanguage = () =>
            _accountSettingsService.ChangePreferredLanguage(SessionToken, UnsupportedLanguageCode);

        Assert.Throws<FaultException<UnsupportedLanguageFault>>(changeLanguage);
    }

    [Fact]
    public void ChangePreferredLanguage_TwoConcurrentChanges_ThrowsUntypedFault()
    {
        _preferredLanguageService.WhenForAnyArgs(service => service.ChangePreferredLanguage(default!, default!))
            .Throw(new ConcurrentChangeException());

        Action changeLanguage = () => _accountSettingsService.ChangePreferredLanguage(SessionToken, LanguageCode);

        Assert.Throws<FaultException>(changeLanguage);
    }

    [Fact]
    public void ChangePreferredLanguage_ConcurrentChange_TriesOnceMore()
    {
        _preferredLanguageService.WhenForAnyArgs(service => service.ChangePreferredLanguage(default!, default!))
            .Do(Callback.FirstThrow(new ConcurrentChangeException()));

        _accountSettingsService.ChangePreferredLanguage(SessionToken, LanguageCode);

        _preferredLanguageService.ReceivedWithAnyArgs(TwoTries).ChangePreferredLanguage(default!, default!);
    }

    [Fact]
    public void LogOut_SessionToken_AsksWithSameAttempt()
    {
        _accountSettingsService.LogOut(SessionToken);

        _logoutService.Received(1).LogOut(_sessionAttempt);
    }

    [Fact]
    public void LogOut_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action logOut = () => _accountSettingsService.LogOut(null);

        Assert.Throws<FaultException<InvalidSessionFault>>(logOut);
    }

    [Fact]
    public void LogOut_InvalidSession_ThrowsInvalidSessionFault()
    {
        _logoutService.WhenForAnyArgs(service => service.LogOut(default!)).Throw(new InvalidSessionException());

        Action logOut = () => _accountSettingsService.LogOut(SessionToken);

        Assert.Throws<FaultException<InvalidSessionFault>>(logOut);
    }

    private static PasswordChangeRejectionReason? RecordRejectionReason(Action changePassword)
    {
        Exception? exception = Record.Exception(changePassword);
        var rejection = exception as FaultException<PasswordChangeRejectedFault>;
        return rejection?.Detail.Reason;
    }
}
