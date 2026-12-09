using System;
using System.ServiceModel;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Accounts;
using Xunit;

namespace Bastion.Client.Tests.Accounts;

public sealed class TestTwoFactorClient
{
    private const string SessionToken = "session-token";
    private const string Password = "Secret#2026";
    private const TwoFactorRejectionReason UnknownReason = (TwoFactorRejectionReason)99;

    private readonly FakeTwoFactorService _service = new();
    private readonly TwoFactorClient _twoFactorClient;

    public TestTwoFactorClient()
    {
        var channel = new FakeServiceChannel<ITwoFactorService>(_service);
        _twoFactorClient = new TwoFactorClient(channel);
    }

    public static TheoryData<TwoFactorRejectionReason> RejectionReasons =>
        EnumTheoryData.ListAllValues<TwoFactorRejectionReason>();

    [Theory]
    [MemberData(nameof(RejectionReasons))]
    public void StartEnablingTwoFactor_RejectedFault_ThrowsSameRejection(TwoFactorRejectionReason reason)
    {
        var fault = new TwoFactorRejectedFault { Reason = reason };
        _service.Failure = new FaultException<TwoFactorRejectedFault>(fault);
        Action startEnablingTwoFactor = () => _twoFactorClient.StartEnablingTwoFactor(SessionToken, Password);

        Exception? exception = Record.Exception(startEnablingTwoFactor);

        var rejected = exception as TwoFactorRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void StartEnablingTwoFactor_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new TwoFactorRejectedFault { Reason = UnknownReason };
        _service.Failure = new FaultException<TwoFactorRejectedFault>(fault);

        Action startEnablingTwoFactor = () => _twoFactorClient.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Throws<ArgumentOutOfRangeException>(startEnablingTwoFactor);
    }
}
