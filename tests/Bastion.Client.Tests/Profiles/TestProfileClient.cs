using System;
using System.ServiceModel;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Profiles;
using Xunit;

namespace Bastion.Client.Tests.Profiles;

public sealed class TestProfileClient
{
    private const string SessionToken = "session-token";
    private const byte IconId = 3;
    private const ProfileRejectionReason UnknownReason = (ProfileRejectionReason)99;

    private static readonly EditableProfile _profileWithoutLinks = new(IconId, []);

    private readonly FakeProfileService _service = new();
    private readonly ProfileClient _profileClient;

    public TestProfileClient()
    {
        var channel = new FakeServiceChannel<IProfileService>(_service);
        _profileClient = new ProfileClient(channel);
    }

    public static TheoryData<ProfileRejectionReason> RejectionReasons =>
        EnumTheoryData.ListAllValues<ProfileRejectionReason>();

    [Theory]
    [MemberData(nameof(RejectionReasons))]
    public void SaveProfile_RejectedFault_ThrowsSameRejection(ProfileRejectionReason reason)
    {
        var fault = new ProfileRejectedFault { Reason = reason };
        _service.Failure = new FaultException<ProfileRejectedFault>(fault);
        Action saveProfile = () => _profileClient.SaveProfile(SessionToken, _profileWithoutLinks);

        Exception? exception = Record.Exception(saveProfile);

        var rejected = exception as ProfileRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void SaveProfile_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new ProfileRejectedFault { Reason = UnknownReason };
        _service.Failure = new FaultException<ProfileRejectedFault>(fault);

        Action saveProfile = () => _profileClient.SaveProfile(SessionToken, _profileWithoutLinks);

        Assert.Throws<ArgumentOutOfRangeException>(saveProfile);
    }
}
