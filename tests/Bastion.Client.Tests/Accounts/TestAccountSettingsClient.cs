using System;
using System.ServiceModel;
using Bastion.Client.Networking.Accounts.Settings;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Accounts.Settings;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bastion.Client.Tests.Accounts;

public sealed class TestAccountSettingsClient
{
    private const string SessionToken = "session-token";
    private const string CurrentPassword = "Secret#2026";
    private const string NewPassword = "High-Tower9";
    private const int ClosedSessionCount = 2;
    private const PasswordChangeRejectionReason UnknownReason = (PasswordChangeRejectionReason)99;

    private readonly IAccountSettingsService _service = Substitute.For<IAccountSettingsService>();
    private readonly AccountSettingsClient _accountSettingsClient;

    public TestAccountSettingsClient()
    {
        var channel = new FakeServiceChannel<IAccountSettingsService>(_service);
        _accountSettingsClient = new AccountSettingsClient(channel);
    }

    public static TheoryData<PasswordChangeRejectionReason> RejectionReasons =>
        EnumTheoryData.ListAllValues<PasswordChangeRejectionReason>();

    [Theory]
    [MemberData(nameof(RejectionReasons))]
    public void ChangePassword_RejectedFault_ThrowsSameRejection(PasswordChangeRejectionReason reason)
    {
        var fault = new PasswordChangeRejectedFault { Reason = reason };
        _service.ChangePassword(default, default)
            .ThrowsForAnyArgs(new FaultException<PasswordChangeRejectedFault>(fault));
        Action changePassword = () => _accountSettingsClient.ChangePassword(SessionToken, CurrentPassword, NewPassword);

        Exception? exception = Record.Exception(changePassword);

        var rejected = exception as PasswordChangeRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void ChangePassword_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new PasswordChangeRejectedFault { Reason = UnknownReason };
        _service.ChangePassword(default, default)
            .ThrowsForAnyArgs(new FaultException<PasswordChangeRejectedFault>(fault));

        Action changePassword = () => _accountSettingsClient.ChangePassword(SessionToken, CurrentPassword, NewPassword);

        Assert.Throws<ArgumentOutOfRangeException>(changePassword);
    }

    [Fact]
    public void ChangePassword_NullSessionToken_ThrowsArgumentNullException()
    {
        Action changePassword = () => _accountSettingsClient.ChangePassword(null!, CurrentPassword, NewPassword);

        Assert.Throws<ArgumentNullException>("sessionToken", changePassword);
    }

    [Fact]
    public void ChangePassword_NullCurrentPassword_ThrowsArgumentNullException()
    {
        Action changePassword = () => _accountSettingsClient.ChangePassword(SessionToken, null!, NewPassword);

        Assert.Throws<ArgumentNullException>("currentPassword", changePassword);
    }

    [Fact]
    public void ChangePassword_NullNewPassword_ThrowsArgumentNullException()
    {
        Action changePassword = () => _accountSettingsClient.ChangePassword(SessionToken, CurrentPassword, null!);

        Assert.Throws<ArgumentNullException>("newPassword", changePassword);
    }

    [Fact]
    public void ChangePassword_AnyForm_SendsBothPasswords()
    {
        _accountSettingsClient.ChangePassword(SessionToken, CurrentPassword, NewPassword);

        _service.Received(1).ChangePassword(
            Arg.Any<string>(),
            Arg.Is<PasswordChangeForm>(form =>
                form.CurrentPassword == CurrentPassword && form.NewPassword == NewPassword));
    }

    [Fact]
    public void ChangePassword_AnyForm_SendsTheSessionToken()
    {
        _accountSettingsClient.ChangePassword(SessionToken, CurrentPassword, NewPassword);

        _service.Received(1).ChangePassword(SessionToken, Arg.Any<PasswordChangeForm>());
    }

    [Fact]
    public void ChangePassword_ServerClosedSessions_ReturnsSameCount()
    {
        _service.ChangePassword(default, default).ReturnsForAnyArgs(ClosedSessionCount);

        int closedSessions = _accountSettingsClient.ChangePassword(SessionToken, CurrentPassword, NewPassword);

        Assert.Equal(ClosedSessionCount, closedSessions);
    }

    [Fact]
    public void ChangePassword_LostConnection_ThrowsConnectionLostException()
    {
        _service.ChangePassword(default, default).ThrowsForAnyArgs(new CommunicationException());

        Action changePassword = () => _accountSettingsClient.ChangePassword(SessionToken, CurrentPassword, NewPassword);

        Assert.Throws<ConnectionLostException>(changePassword);
    }

    [Fact]
    public void ChangePassword_TimedOut_ThrowsConnectionLostException()
    {
        _service.ChangePassword(default, default).ThrowsForAnyArgs(new TimeoutException());

        Action changePassword = () => _accountSettingsClient.ChangePassword(SessionToken, CurrentPassword, NewPassword);

        Assert.Throws<ConnectionLostException>(changePassword);
    }

    [Fact]
    public void LogOut_NullSessionToken_ThrowsArgumentNullException()
    {
        Action logOut = () => _accountSettingsClient.LogOut(null!);

        Assert.Throws<ArgumentNullException>("sessionToken", logOut);
    }

    [Fact]
    public void LogOut_AnyToken_SendsTheSessionToken()
    {
        _accountSettingsClient.LogOut(SessionToken);

        _service.Received(1).LogOut(SessionToken);
    }
}
