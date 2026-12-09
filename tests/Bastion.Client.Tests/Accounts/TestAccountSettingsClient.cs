using System;
using System.ServiceModel;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Accounts;
using Xunit;

namespace Bastion.Client.Tests.Accounts;

public sealed class TestAccountSettingsClient
{
    private const string SessionToken = "session-token";
    private const string CurrentPassword = "Secret#2026";
    private const string NewPassword = "High-Tower9";
    private const PasswordChangeRejectionReason UnknownReason = (PasswordChangeRejectionReason)99;

    private readonly FakeAccountSettingsService _service = new();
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
        _service.Failure = new FaultException<PasswordChangeRejectedFault>(fault);
        Action changePassword = () => _accountSettingsClient.ChangePassword(SessionToken, CurrentPassword, NewPassword);

        Exception? exception = Record.Exception(changePassword);

        var rejected = exception as PasswordChangeRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void ChangePassword_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new PasswordChangeRejectedFault { Reason = UnknownReason };
        _service.Failure = new FaultException<PasswordChangeRejectedFault>(fault);

        Action changePassword = () => _accountSettingsClient.ChangePassword(SessionToken, CurrentPassword, NewPassword);

        Assert.Throws<ArgumentOutOfRangeException>(changePassword);
    }
}
