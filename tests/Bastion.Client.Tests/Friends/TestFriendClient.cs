using System;
using System.ServiceModel;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Friends;
using Xunit;

namespace Bastion.Client.Tests.Friends;

public sealed class TestFriendClient
{
    private const string SessionToken = "session-token";
    private const string FriendCode = "MA3R7T";
    private const FriendshipRejectionReason UnknownReason = (FriendshipRejectionReason)99;

    private readonly FakeFriendshipService _service = new();
    private readonly FriendClient _friendClient;

    public TestFriendClient()
    {
        var channel = new FakeServiceChannel<IFriendshipService>(_service);
        _friendClient = new FriendClient(channel);
    }

    public static TheoryData<FriendshipRejectionReason> RejectionReasons =>
        EnumTheoryData.ListAllValues<FriendshipRejectionReason>();

    [Theory]
    [MemberData(nameof(RejectionReasons))]
    public void SendFriendRequest_RejectedFault_ThrowsSameRejection(FriendshipRejectionReason reason)
    {
        var fault = new FriendshipRejectedFault { Reason = reason };
        _service.Failure = new FaultException<FriendshipRejectedFault>(fault);
        Action sendFriendRequest = () => _friendClient.SendFriendRequest(SessionToken, FriendCode);

        Exception? exception = Record.Exception(sendFriendRequest);

        var rejected = exception as FriendshipRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void SendFriendRequest_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new FriendshipRejectedFault { Reason = UnknownReason };
        _service.Failure = new FaultException<FriendshipRejectedFault>(fault);

        Action sendFriendRequest = () => _friendClient.SendFriendRequest(SessionToken, FriendCode);

        Assert.Throws<ArgumentOutOfRangeException>(sendFriendRequest);
    }
}
