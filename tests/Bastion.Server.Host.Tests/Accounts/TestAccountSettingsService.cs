using System;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Sessions;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Accounts;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using Microsoft.EntityFrameworkCore;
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
    private const PasswordChangeRejection UnknownRejection = (PasswordChangeRejection)99;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new(CallerAddressOutsideCall, string.Empty, string.Empty);
    private static readonly SessionAttempt _sessionAttempt = new(SessionToken, _connection, _now);
    private static readonly PasswordChangeForm _form = new()
    {
        CurrentPassword = CurrentPassword,
        NewPassword = NewPassword,
    };

    private readonly FakePasswordChangeService _passwordChangeService = new();
    private readonly FakeLogoutService _logoutService = new();
    private readonly AccountSettingsService _accountSettingsService;

    public TestAccountSettingsService()
    {
        var clock = new FixedTimeProvider(_now);
        _accountSettingsService = new AccountSettingsService(_passwordChangeService, _logoutService, clock);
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

        Assert.Equal((_sessionAttempt, expectedChange), SummarizePasswordChange());
    }

    [Fact]
    public void ChangePassword_FormWithoutPasswords_AsksWithEmptyPasswords()
    {
        var form = new PasswordChangeForm();
        var expectedChange = new PasswordChange(string.Empty, string.Empty);

        _accountSettingsService.ChangePassword(SessionToken, form);

        Assert.Equal(expectedChange, _passwordChangeService.ReceivedChange);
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
        _passwordChangeService.Failure = new InvalidSessionException();

        Action changePassword = () => _accountSettingsService.ChangePassword(SessionToken, _form);

        Assert.Throws<FaultException<InvalidSessionFault>>(changePassword);
    }

    [Theory]
    [MemberData(nameof(Rejections))]
    public void ChangePassword_Rejected_ThrowsSameRejection(
        PasswordChangeRejection rejection,
        PasswordChangeRejectionReason expectedReason)
    {
        _passwordChangeService.Failure = new PasswordChangeRejectedException(rejection);

        Action changePassword = () => _accountSettingsService.ChangePassword(SessionToken, _form);

        Assert.Equal(expectedReason, RecordRejectionReason(changePassword));
    }

    [Fact]
    public void ChangePassword_UnknownRejection_ThrowsArgumentOutOfRangeException()
    {
        _passwordChangeService.Failure = new PasswordChangeRejectedException(UnknownRejection);

        Action changePassword = () => _accountSettingsService.ChangePassword(SessionToken, _form);

        Assert.Throws<ArgumentOutOfRangeException>(changePassword);
    }

    [Fact]
    public void ChangePassword_AccountRestricted_ThrowsAccountRestrictedFault()
    {
        _passwordChangeService.Failure = new AccountRestrictedException(AccountRestriction.Locked, LockMinutes);

        Action changePassword = () => _accountSettingsService.ChangePassword(SessionToken, _form);

        Assert.Throws<FaultException<AccountRestrictedFault>>(changePassword);
    }

    [Fact]
    public void ChangePassword_SaveFailure_ThrowsUntypedFault()
    {
        _passwordChangeService.Failure = new DbUpdateException();

        Action changePassword = () => _accountSettingsService.ChangePassword(SessionToken, _form);

        Assert.Throws<FaultException>(changePassword);
    }

    [Fact]
    public void ChangePassword_DatabaseFailure_ThrowsUntypedFault()
    {
        _passwordChangeService.Failure = new FakeDbException();

        Action changePassword = () => _accountSettingsService.ChangePassword(SessionToken, _form);

        Assert.Throws<FaultException>(changePassword);
    }

    [Fact]
    public void ChangePassword_DatabaseFailure_KeepsDatabaseMessageOut()
    {
        _passwordChangeService.Failure = new FakeDbException();
        Action changePassword = () => _accountSettingsService.ChangePassword(SessionToken, _form);

        Exception? exception = Record.Exception(changePassword);

        Assert.DoesNotContain(FakeDbException.UnreachableDatabaseMessage, exception?.Message);
    }

    [Fact]
    public void ChangePassword_ClosedSessions_ReturnsSameCount()
    {
        _passwordChangeService.ClosedSessionCountAnswer = TwoClosedSessions;

        int closedSessionCount = _accountSettingsService.ChangePassword(SessionToken, _form);

        Assert.Equal(TwoClosedSessions, closedSessionCount);
    }

    [Fact]
    public void LogOut_SessionToken_AsksWithSameAttempt()
    {
        _accountSettingsService.LogOut(SessionToken);

        Assert.Equal(_sessionAttempt, _logoutService.ReceivedAttempt);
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
        _logoutService.Failure = new InvalidSessionException();

        Action logOut = () => _accountSettingsService.LogOut(SessionToken);

        Assert.Throws<FaultException<InvalidSessionFault>>(logOut);
    }

    [Fact]
    public void LogOut_SaveFailure_ThrowsUntypedFault()
    {
        _logoutService.Failure = new DbUpdateException();

        Action logOut = () => _accountSettingsService.LogOut(SessionToken);

        Assert.Throws<FaultException>(logOut);
    }

    [Fact]
    public void LogOut_DatabaseFailure_ThrowsUntypedFault()
    {
        _logoutService.Failure = new FakeDbException();

        Action logOut = () => _accountSettingsService.LogOut(SessionToken);

        Assert.Throws<FaultException>(logOut);
    }

    private static PasswordChangeRejectionReason? RecordRejectionReason(Action changePassword)
    {
        Exception? exception = Record.Exception(changePassword);
        var rejection = exception as FaultException<PasswordChangeRejectedFault>;
        return rejection?.Detail.Reason;
    }

    private (SessionAttempt, PasswordChange) SummarizePasswordChange()
    {
        return (_passwordChangeService.ReceivedAttempt, _passwordChangeService.ReceivedChange);
    }
}
