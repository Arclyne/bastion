using System;
using System.ServiceModel;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Matches;
using Xunit;

namespace Bastion.Client.Tests.Matches;

public sealed class TestMatchClient
{
    private const string SessionToken = "session-token";
    private const int MatchId = 42;
    private const short FirstMoveNumber = 1;
    private const string CenterGroove = "e4";
    private const WallRejectionReason UnknownWallReason = (WallRejectionReason)99;
    private const DrawOfferRejectionReason UnknownDrawOfferReason = (DrawOfferRejectionReason)99;

    private static readonly ChosenWall _centerWall = new()
    {
        MatchId = MatchId,
        MoveNumber = FirstMoveNumber,
        Groove = CenterGroove,
        Orientation = PlacedWallOrientation.Horizontal,
    };

    private readonly FakeMatchService _service = new();
    private readonly MatchClient _matchClient;

    public TestMatchClient()
    {
        var channel = new FakeServiceChannel<IMatchService>(_service);
        _matchClient = new MatchClient(channel, new FakeNotificationClient());
    }

    public static TheoryData<WallRejectionReason> WallRejectionReasons =>
        EnumTheoryData.ListAllValues<WallRejectionReason>();

    public static TheoryData<DrawOfferRejectionReason> DrawOfferRejectionReasons =>
        EnumTheoryData.ListAllValues<DrawOfferRejectionReason>();

    [Theory]
    [MemberData(nameof(WallRejectionReasons))]
    public void PlaceWall_IllegalWallFault_ThrowsSameRejection(WallRejectionReason reason)
    {
        var fault = new IllegalWallFault { Reason = reason };
        _service.Failure = new FaultException<IllegalWallFault>(fault);
        Action placeWall = () => _matchClient.PlaceWall(SessionToken, _centerWall);

        Exception? exception = Record.Exception(placeWall);

        var rejected = exception as IllegalWallException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void PlaceWall_UnknownWallReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new IllegalWallFault { Reason = UnknownWallReason };
        _service.Failure = new FaultException<IllegalWallFault>(fault);

        Action placeWall = () => _matchClient.PlaceWall(SessionToken, _centerWall);

        Assert.Throws<ArgumentOutOfRangeException>(placeWall);
    }

    [Theory]
    [MemberData(nameof(DrawOfferRejectionReasons))]
    public void OfferDraw_RejectedFault_ThrowsSameRefusal(DrawOfferRejectionReason reason)
    {
        var fault = new DrawOfferRejectedFault { Reason = reason };
        _service.Failure = new FaultException<DrawOfferRejectedFault>(fault);
        Action offerDraw = () => _matchClient.OfferDraw(SessionToken, MatchId);

        Exception? exception = Record.Exception(offerDraw);

        var rejected = exception as DrawOfferRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Refusal.ToString());
    }

    [Fact]
    public void OfferDraw_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new DrawOfferRejectedFault { Reason = UnknownDrawOfferReason };
        _service.Failure = new FaultException<DrawOfferRejectedFault>(fault);

        Action offerDraw = () => _matchClient.OfferDraw(SessionToken, MatchId);

        Assert.Throws<ArgumentOutOfRangeException>(offerDraw);
    }
}
