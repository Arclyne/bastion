using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Networking.Matches.Connection;
using Bastion.Client.Networking.Matches.Draws;
using Bastion.Client.Networking.Matches.Moves;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Matches;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;
using PawnMoveSummary = (int? MatchId, short? MoveNumber, string? ToSquare);
using TurnSummary = (byte? CurrentTurnOrder, short? NextMoveNumber);
using WallSummary = (
    int? MatchId,
    short? MoveNumber,
    string? Groove,
    Bastion.Contracts.Matches.WallOrientation? Orientation);

namespace Bastion.Client.Tests.Matches;

public sealed class TestMatchClient
{
    private const string SessionToken = "session-token";
    private const string RivalNickname = "kobo";
    private const int MatchId = 42;
    private const short FirstMoveNumber = 1;
    private const short ThirdMoveNumber = 3;
    private const string CenterGroove = "e4";
    private const string TargetSquare = "e2";
    private const byte FirstTurn = 1;
    private const byte SecondTurn = 2;
    private const int MovesLeft = 4;
    private const short InitialElo = 1500;
    private const short FinalElo = 1488;
    private const byte SecondPlace = 2;
    private const int TwoActivePlayers = 2;
    private const WallRejectionReason UnknownWallReason = (WallRejectionReason)99;
    private const DrawOfferRejectionReason UnknownDrawOfferReason = (DrawOfferRejectionReason)99;
    private const PlacedWallOrientation UnknownOrientation = (PlacedWallOrientation)99;

    private static readonly ChosenWall _centerWall = new()
    {
        MatchId = MatchId,
        MoveNumber = FirstMoveNumber,
        Groove = CenterGroove,
        Orientation = PlacedWallOrientation.Horizontal,
    };

    private static readonly ChosenPawnMove _forwardMove = new(MatchId, ThirdMoveNumber, TargetSquare);

    private readonly IMatchService _service = Substitute.For<IMatchService>();
    private readonly FakeNotificationClient _notificationClient = new();
    private readonly MatchClient _matchClient;
    private EventArgs? _receivedEventArgs;

    public TestMatchClient()
    {
        _service.PreviewAbandonment(default, default).ReturnsForAnyArgs(new AbandonmentPreview());
        _service.FindOngoingMatch(default).ReturnsForAnyArgs(new OngoingMatch());
        _service.RejoinMatch(default, default).ReturnsForAnyArgs(new MatchSnapshot());
        _service.ResumeMatch(default, default).ReturnsForAnyArgs(new MatchSnapshot());
        var channel = new FakeServiceChannel<IMatchService>(_service);
        _matchClient = new MatchClient(channel, _notificationClient);
    }

    public static TheoryData<WallRejectionReason> WallRejectionReasons =>
        EnumTheoryData.ListAllValues<WallRejectionReason>();

    public static TheoryData<DrawOfferRejectionReason> DrawOfferRejectionReasons =>
        EnumTheoryData.ListAllValues<DrawOfferRejectionReason>();

    [Fact]
    public void AbandonMatch_NullSessionToken_ThrowsArgumentNullException()
    {
        Action abandonMatch = () => _matchClient.AbandonMatch(null!, MatchId);

        Assert.Throws<ArgumentNullException>("sessionToken", abandonMatch);
    }

    [Fact]
    public void AbandonMatch_AnyMatch_SendsTokenAndMatch()
    {
        _matchClient.AbandonMatch(SessionToken, MatchId);

        _service.Received(1).AbandonMatch(SessionToken, MatchId);
    }

    [Fact]
    public void AbandonMatch_MatchNotJoinedFault_ThrowsMatchNotJoinedException()
    {
        _service
            .WhenForAnyArgs(service => service.AbandonMatch(default, default))
            .Throw(new FaultException<MatchNotJoinedFault>(new MatchNotJoinedFault()));

        Action abandonMatch = () => _matchClient.AbandonMatch(SessionToken, MatchId);

        Assert.Throws<MatchNotJoinedException>(abandonMatch);
    }

    [Fact]
    public void AbandonMatch_LostConnection_ThrowsConnectionLostException()
    {
        _service.WhenForAnyArgs(service => service.AbandonMatch(default, default)).Throw(new CommunicationException());

        Action abandonMatch = () => _matchClient.AbandonMatch(SessionToken, MatchId);

        Assert.Throws<ConnectionLostException>(abandonMatch);
    }

    [Fact]
    public void PreviewAbandonment_NullSessionToken_ThrowsArgumentNullException()
    {
        Action previewAbandonment = () => _matchClient.PreviewAbandonment(null!, MatchId);

        Assert.Throws<ArgumentNullException>("sessionToken", previewAbandonment);
    }

    [Fact]
    public void PreviewAbandonment_AnyMatch_SendsTokenAndMatch()
    {
        _matchClient.PreviewAbandonment(SessionToken, MatchId);

        _service.Received(1).PreviewAbandonment(SessionToken, MatchId);
    }

    [Fact]
    public void PreviewAbandonment_RankedPreview_KeepsThePreview()
    {
        var serverPreview = new AbandonmentPreview
        {
            IsRanked = true,
            InitialElo = InitialElo,
            FinalElo = FinalElo,
            Placement = SecondPlace,
            ActivePlayerCount = TwoActivePlayers,
        };
        _service.PreviewAbandonment(default, default).ReturnsForAnyArgs(serverPreview);
        var expectedPreview = new PreviewedAbandonment
        {
            IsRanked = true,
            InitialElo = InitialElo,
            FinalElo = FinalElo,
            Placement = SecondPlace,
            ActivePlayerCount = TwoActivePlayers,
        };

        PreviewedAbandonment preview = _matchClient.PreviewAbandonment(SessionToken, MatchId);

        Assert.Equal(expectedPreview, preview);
    }

    [Fact]
    public void PreviewAbandonment_TimedOut_ThrowsConnectionLostException()
    {
        _service.PreviewAbandonment(default, default).ThrowsForAnyArgs(new TimeoutException());

        Action previewAbandonment = () => _matchClient.PreviewAbandonment(SessionToken, MatchId);

        Assert.Throws<ConnectionLostException>(previewAbandonment);
    }

    [Fact]
    public void MovePawn_NullSessionToken_ThrowsArgumentNullException()
    {
        Action movePawn = () => _matchClient.MovePawn(null!, _forwardMove);

        Assert.Throws<ArgumentNullException>("sessionToken", movePawn);
    }

    [Fact]
    public void MovePawn_NullMove_ThrowsArgumentNullException()
    {
        Action movePawn = () => _matchClient.MovePawn(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("chosenMove", movePawn);
    }

    [Fact]
    public void MovePawn_AnyMove_SendsTheToken()
    {
        _matchClient.MovePawn(SessionToken, _forwardMove);

        _service.Received(1).MovePawn(SessionToken, Arg.Any<PawnMove>());
    }

    [Fact]
    public void MovePawn_AnyMove_SendsTheMove()
    {
        PawnMoveSummary expectedMove = (MatchId, ThirdMoveNumber, TargetSquare);

        _matchClient.MovePawn(SessionToken, _forwardMove);

        _service.Received(1).MovePawn(
            Arg.Any<string>(),
            Arg.Is<PawnMove>(pawnMove => Summarize(pawnMove).Equals(expectedMove)));
    }

    [Fact]
    public void MovePawn_NotYourTurnFault_KeepsTheCurrentTurn()
    {
        var fault = new NotYourTurnFault { CurrentTurnOrder = SecondTurn, NextMoveNumber = ThirdMoveNumber };
        _service
            .WhenForAnyArgs(service => service.MovePawn(default, default))
            .Throw(new FaultException<NotYourTurnFault>(fault));
        TurnSummary expectedTurn = (SecondTurn, ThirdMoveNumber);
        Action movePawn = () => _matchClient.MovePawn(SessionToken, _forwardMove);

        Exception? exception = Record.Exception(movePawn);

        var notYourTurn = exception as NotYourTurnException;
        Assert.Equal(expectedTurn, (notYourTurn?.CurrentTurnOrder, notYourTurn?.NextMoveNumber));
    }

    [Fact]
    public void MovePawn_IllegalMoveFault_ThrowsIllegalMoveException()
    {
        _service
            .WhenForAnyArgs(service => service.MovePawn(default, default))
            .Throw(new FaultException<IllegalMoveFault>(new IllegalMoveFault()));

        Action movePawn = () => _matchClient.MovePawn(SessionToken, _forwardMove);

        Assert.Throws<IllegalMoveException>(movePawn);
    }

    [Fact]
    public void MovePawn_UntypedFault_ThrowsServerErrorException()
    {
        _service.WhenForAnyArgs(service => service.MovePawn(default, default)).Throw(new FaultException());

        Action movePawn = () => _matchClient.MovePawn(SessionToken, _forwardMove);

        Assert.Throws<ServerErrorException>(movePawn);
    }

    [Fact]
    public void MovePawn_LostConnection_ThrowsConnectionLostException()
    {
        _service.WhenForAnyArgs(service => service.MovePawn(default, default)).Throw(new CommunicationException());

        Action movePawn = () => _matchClient.MovePawn(SessionToken, _forwardMove);

        Assert.Throws<ConnectionLostException>(movePawn);
    }

    [Fact]
    public void PlaceWall_NullSessionToken_ThrowsArgumentNullException()
    {
        Action placeWall = () => _matchClient.PlaceWall(null!, _centerWall);

        Assert.Throws<ArgumentNullException>("sessionToken", placeWall);
    }

    [Fact]
    public void PlaceWall_NullWall_ThrowsArgumentNullException()
    {
        Action placeWall = () => _matchClient.PlaceWall(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("wall", placeWall);
    }

    [Fact]
    public void PlaceWall_AnyWall_SendsTheToken()
    {
        _matchClient.PlaceWall(SessionToken, _centerWall);

        _service.Received(1).PlaceWall(SessionToken, Arg.Any<WallPlacement>());
    }

    [Fact]
    public void PlaceWall_AnyWall_SendsTheWall()
    {
        WallSummary expectedWall = (MatchId, FirstMoveNumber, CenterGroove, WallOrientation.Horizontal);

        _matchClient.PlaceWall(SessionToken, _centerWall);

        _service.Received(1).PlaceWall(
            Arg.Any<string>(),
            Arg.Is<WallPlacement>(placement => Summarize(placement).Equals(expectedWall)));
    }

    [Theory]
    [InlineData(PlacedWallOrientation.Horizontal, WallOrientation.Horizontal)]
    [InlineData(PlacedWallOrientation.Vertical, WallOrientation.Vertical)]
    public void PlaceWall_AnyOrientation_SendsSameOrientation(
        PlacedWallOrientation orientation,
        WallOrientation expected)
    {
        ChosenWall wall = _centerWall with { Orientation = orientation };

        _matchClient.PlaceWall(SessionToken, wall);

        _service.Received(1).PlaceWall(
            Arg.Any<string>(),
            Arg.Is<WallPlacement>(placement => placement.Orientation == expected));
    }

    [Fact]
    public void PlaceWall_UnknownOrientation_ThrowsArgumentOutOfRangeException()
    {
        ChosenWall wall = _centerWall with { Orientation = UnknownOrientation };

        Action placeWall = () => _matchClient.PlaceWall(SessionToken, wall);

        Assert.Throws<ArgumentOutOfRangeException>(placeWall);
    }

    [Theory]
    [MemberData(nameof(WallRejectionReasons))]
    public void PlaceWall_IllegalWallFault_ThrowsSameRejection(WallRejectionReason reason)
    {
        var fault = new IllegalWallFault { Reason = reason };
        _service
            .WhenForAnyArgs(service => service.PlaceWall(default, default))
            .Throw(new FaultException<IllegalWallFault>(fault));
        Action placeWall = () => _matchClient.PlaceWall(SessionToken, _centerWall);

        Exception? exception = Record.Exception(placeWall);

        var rejected = exception as IllegalWallException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void PlaceWall_UnknownWallReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new IllegalWallFault { Reason = UnknownWallReason };
        _service
            .WhenForAnyArgs(service => service.PlaceWall(default, default))
            .Throw(new FaultException<IllegalWallFault>(fault));

        Action placeWall = () => _matchClient.PlaceWall(SessionToken, _centerWall);

        Assert.Throws<ArgumentOutOfRangeException>(placeWall);
    }

    [Fact]
    public void PlaceWall_BlockingWall_KeepsTheBlockedPlayer()
    {
        var fault = new IllegalWallFault { Reason = WallRejectionReason.WouldBlockPlayer, BlockedTurnOrder = SecondTurn };
        _service
            .WhenForAnyArgs(service => service.PlaceWall(default, default))
            .Throw(new FaultException<IllegalWallFault>(fault));
        Action placeWall = () => _matchClient.PlaceWall(SessionToken, _centerWall);

        Exception? exception = Record.Exception(placeWall);

        var rejected = exception as IllegalWallException;
        Assert.Equal(SecondTurn, rejected?.BlockedTurnOrder);
    }

    [Fact]
    public void PlaceWall_TimedOut_ThrowsConnectionLostException()
    {
        _service.WhenForAnyArgs(service => service.PlaceWall(default, default)).Throw(new TimeoutException());

        Action placeWall = () => _matchClient.PlaceWall(SessionToken, _centerWall);

        Assert.Throws<ConnectionLostException>(placeWall);
    }

    [Fact]
    public void FindOngoingMatch_NullSessionToken_ThrowsArgumentNullException()
    {
        Action findOngoingMatch = () => _matchClient.FindOngoingMatch(null!);

        Assert.Throws<ArgumentNullException>("sessionToken", findOngoingMatch);
    }

    [Fact]
    public void FindOngoingMatch_AnyToken_SendsTheToken()
    {
        _matchClient.FindOngoingMatch(SessionToken);

        _service.Received(1).FindOngoingMatch(SessionToken);
    }

    [Fact]
    public void FindOngoingMatch_FoundMatch_ReturnsTheMatch()
    {
        var snapshot = new MatchSnapshot { MatchId = MatchId };
        _service.FindOngoingMatch(default).ReturnsForAnyArgs(new OngoingMatch { IsFound = true, Snapshot = snapshot });

        FoundOngoingMatch ongoingMatch = _matchClient.FindOngoingMatch(SessionToken);

        Assert.Equal(MatchId, ongoingMatch.Match?.FoundMatch.MatchId);
    }

    [Fact]
    public void FindOngoingMatch_LostConnection_ThrowsConnectionLostException()
    {
        _service.FindOngoingMatch(default).ThrowsForAnyArgs(new CommunicationException());

        Action findOngoingMatch = () => _matchClient.FindOngoingMatch(SessionToken);

        Assert.Throws<ConnectionLostException>(findOngoingMatch);
    }

    [Fact]
    public void RejoinMatch_NullSessionToken_ThrowsArgumentNullException()
    {
        Action rejoinMatch = () => _matchClient.RejoinMatch(null!, MatchId);

        Assert.Throws<ArgumentNullException>("sessionToken", rejoinMatch);
    }

    [Fact]
    public void RejoinMatch_AnyMatch_SendsTokenAndMatch()
    {
        _matchClient.RejoinMatch(SessionToken, MatchId);

        _service.Received(1).RejoinMatch(SessionToken, MatchId);
    }

    [Fact]
    public void RejoinMatch_ServerSnapshot_ReturnsTheMatch()
    {
        _service.RejoinMatch(default, default).ReturnsForAnyArgs(new MatchSnapshot { MatchId = MatchId });

        RejoinedMatch rejoinedMatch = _matchClient.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(MatchId, rejoinedMatch.FoundMatch.MatchId);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(MatchId, true)]
    public void FindOngoingMatch_NoMatchInProgress_SaysIfOneWasMissed(int missedMatchId, bool isMissed)
    {
        _service.FindOngoingMatch(default).ReturnsForAnyArgs(new OngoingMatch { MissedMatchId = missedMatchId });

        FoundOngoingMatch foundMatch = _matchClient.FindOngoingMatch(SessionToken);

        Assert.Equal((missedMatchId, isMissed), (foundMatch.MissedMatchId, foundMatch.HasMissedMatch));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(MatchEndReason.Goal, EndedMatchReason.Goal)]
    public void RejoinMatch_ServerSnapshot_SaysWhyAPlayerFinished(
        MatchEndReason? endReason,
        EndedMatchReason? expectedReason)
    {
        SnapshotPlayer[] players = [new SnapshotPlayer { EndReason = endReason }];
        _service.RejoinMatch(default, default).ReturnsForAnyArgs(new MatchSnapshot { Players = players });

        RejoinedMatch rejoinedMatch = _matchClient.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(expectedReason, rejoinedMatch.Players[0].EndReason);
    }

    [Fact]
    public void ResumeMatch_NullSessionToken_ThrowsArgumentNullException()
    {
        Action resumeMatch = () => _matchClient.ResumeMatch(null!, MatchId);

        Assert.Throws<ArgumentNullException>("sessionToken", resumeMatch);
    }

    [Fact]
    public void ResumeMatch_AnyMatch_SendsTokenAndMatch()
    {
        _matchClient.ResumeMatch(SessionToken, MatchId);

        _service.Received(1).ResumeMatch(SessionToken, MatchId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ResumeMatch_ServerSnapshot_SaysWhereTheMatchIsPlayed(bool isPlayedElsewhere)
    {
        _service.ResumeMatch(default, default)
            .ReturnsForAnyArgs(new MatchSnapshot { IsPlayedElsewhere = isPlayedElsewhere });

        RejoinedMatch resumedMatch = _matchClient.ResumeMatch(SessionToken, MatchId);

        Assert.Equal(isPlayedElsewhere, resumedMatch.IsPlayedElsewhere);
    }

    [Fact]
    public void RejoinMatch_TimedOut_ThrowsConnectionLostException()
    {
        _service.RejoinMatch(default, default).ThrowsForAnyArgs(new TimeoutException());

        Action rejoinMatch = () => _matchClient.RejoinMatch(SessionToken, MatchId);

        Assert.Throws<ConnectionLostException>(rejoinMatch);
    }

    [Fact]
    public void OfferDraw_NullSessionToken_ThrowsArgumentNullException()
    {
        Action offerDraw = () => _matchClient.OfferDraw(null!, MatchId);

        Assert.Throws<ArgumentNullException>("sessionToken", offerDraw);
    }

    [Fact]
    public void OfferDraw_AnyMatch_SendsTokenAndMatch()
    {
        _matchClient.OfferDraw(SessionToken, MatchId);

        _service.Received(1).OfferDraw(SessionToken, MatchId);
    }

    [Theory]
    [MemberData(nameof(DrawOfferRejectionReasons))]
    public void OfferDraw_RejectedFault_ThrowsSameRefusal(DrawOfferRejectionReason reason)
    {
        var fault = new DrawOfferRejectedFault { Reason = reason };
        _service
            .WhenForAnyArgs(service => service.OfferDraw(default, default))
            .Throw(new FaultException<DrawOfferRejectedFault>(fault));
        Action offerDraw = () => _matchClient.OfferDraw(SessionToken, MatchId);

        Exception? exception = Record.Exception(offerDraw);

        var rejected = exception as DrawOfferRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Refusal.ToString());
    }

    [Fact]
    public void OfferDraw_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new DrawOfferRejectedFault { Reason = UnknownDrawOfferReason };
        _service
            .WhenForAnyArgs(service => service.OfferDraw(default, default))
            .Throw(new FaultException<DrawOfferRejectedFault>(fault));

        Action offerDraw = () => _matchClient.OfferDraw(SessionToken, MatchId);

        Assert.Throws<ArgumentOutOfRangeException>(offerDraw);
    }

    [Fact]
    public void OfferDraw_TooSoon_KeepsTheMovesLeft()
    {
        var fault = new DrawOfferRejectedFault { Reason = DrawOfferRejectionReason.TooSoon, MovesLeft = MovesLeft };
        _service
            .WhenForAnyArgs(service => service.OfferDraw(default, default))
            .Throw(new FaultException<DrawOfferRejectedFault>(fault));
        Action offerDraw = () => _matchClient.OfferDraw(SessionToken, MatchId);

        Exception? exception = Record.Exception(offerDraw);

        var rejected = exception as DrawOfferRejectedException;
        Assert.Equal(MovesLeft, rejected?.MovesLeft);
    }

    [Fact]
    public void OfferDraw_LostConnection_ThrowsConnectionLostException()
    {
        _service.WhenForAnyArgs(service => service.OfferDraw(default, default)).Throw(new CommunicationException());

        Action offerDraw = () => _matchClient.OfferDraw(SessionToken, MatchId);

        Assert.Throws<ConnectionLostException>(offerDraw);
    }

    [Fact]
    public void RespondToDraw_NullSessionToken_ThrowsArgumentNullException()
    {
        Action respondToDraw = () => _matchClient.RespondToDraw(null!, MatchId, true);

        Assert.Throws<ArgumentNullException>("sessionToken", respondToDraw);
    }

    [Fact]
    public void RespondToDraw_Accepted_SendsTheAcceptance()
    {
        _matchClient.RespondToDraw(SessionToken, MatchId, true);

        _service.Received(1).RespondToDraw(SessionToken, MatchId, true);
    }

    [Fact]
    public void RespondToDraw_Declined_SendsTheRefusal()
    {
        _matchClient.RespondToDraw(SessionToken, MatchId, false);

        _service.Received(1).RespondToDraw(Arg.Any<string>(), Arg.Any<int>(), false);
    }

    [Fact]
    public void RespondToDraw_DrawNotPendingFault_ThrowsDrawNotPendingException()
    {
        _service
            .WhenForAnyArgs(service => service.RespondToDraw(default, default, default))
            .Throw(new FaultException<DrawNotPendingFault>(new DrawNotPendingFault()));

        Action respondToDraw = () => _matchClient.RespondToDraw(SessionToken, MatchId, true);

        Assert.Throws<DrawNotPendingException>(respondToDraw);
    }

    [Fact]
    public void RespondToDraw_TimedOut_ThrowsConnectionLostException()
    {
        _service
            .WhenForAnyArgs(service => service.RespondToDraw(default, default, default))
            .Throw(new TimeoutException());

        Action respondToDraw = () => _matchClient.RespondToDraw(SessionToken, MatchId, true);

        Assert.Throws<ConnectionLostException>(respondToDraw);
    }

    [Fact]
    public void ParticipationEnded_Subscribed_ReceivesTheNotification()
    {
        ParticipationEndedEventArgs departure = CreateDeparture();
        _matchClient.ParticipationEnded += RecordEvent;

        _notificationClient.RaiseParticipationEnded(departure);

        Assert.Same(departure, _receivedEventArgs);
    }

    [Fact]
    public void ParticipationEnded_Unsubscribed_IgnoresTheNotification()
    {
        _matchClient.ParticipationEnded += RecordEvent;
        _matchClient.ParticipationEnded -= RecordEvent;

        _notificationClient.RaiseParticipationEnded(CreateDeparture());

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void MatchEnded_Subscribed_ReceivesTheNotification()
    {
        MatchEndedEventArgs ending = CreateEnding();
        _matchClient.MatchEnded += RecordEvent;

        _notificationClient.RaiseMatchEnded(ending);

        Assert.Same(ending, _receivedEventArgs);
    }

    [Fact]
    public void MatchEnded_Unsubscribed_IgnoresTheNotification()
    {
        _matchClient.MatchEnded += RecordEvent;
        _matchClient.MatchEnded -= RecordEvent;

        _notificationClient.RaiseMatchEnded(CreateEnding());

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void PawnMoved_Subscribed_ReceivesTheNotification()
    {
        PawnMovedEventArgs move = CreatePawnMove();
        _matchClient.PawnMoved += RecordEvent;

        _notificationClient.RaisePawnMoved(move);

        Assert.Same(move, _receivedEventArgs);
    }

    [Fact]
    public void PawnMoved_Unsubscribed_IgnoresTheNotification()
    {
        _matchClient.PawnMoved += RecordEvent;
        _matchClient.PawnMoved -= RecordEvent;

        _notificationClient.RaisePawnMoved(CreatePawnMove());

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void WallPlaced_Subscribed_ReceivesTheNotification()
    {
        WallPlacedEventArgs wall = CreatePlacedWall();
        _matchClient.WallPlaced += RecordEvent;

        _notificationClient.RaiseWallPlaced(wall);

        Assert.Same(wall, _receivedEventArgs);
    }

    [Fact]
    public void WallPlaced_Unsubscribed_IgnoresTheNotification()
    {
        _matchClient.WallPlaced += RecordEvent;
        _matchClient.WallPlaced -= RecordEvent;

        _notificationClient.RaiseWallPlaced(CreatePlacedWall());

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void OpponentDisconnected_Subscribed_ReceivesTheNotification()
    {
        OpponentConnectionEventArgs opponent = CreateOpponentConnection();
        _matchClient.OpponentDisconnected += RecordEvent;

        _notificationClient.RaiseOpponentDisconnected(opponent);

        Assert.Same(opponent, _receivedEventArgs);
    }

    [Fact]
    public void OpponentDisconnected_Unsubscribed_IgnoresTheNotification()
    {
        _matchClient.OpponentDisconnected += RecordEvent;
        _matchClient.OpponentDisconnected -= RecordEvent;

        _notificationClient.RaiseOpponentDisconnected(CreateOpponentConnection());

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void OpponentReconnected_Subscribed_ReceivesTheNotification()
    {
        OpponentConnectionEventArgs opponent = CreateOpponentConnection();
        _matchClient.OpponentReconnected += RecordEvent;

        _notificationClient.RaiseOpponentReconnected(opponent);

        Assert.Same(opponent, _receivedEventArgs);
    }

    [Fact]
    public void OpponentReconnected_Unsubscribed_IgnoresTheNotification()
    {
        _matchClient.OpponentReconnected += RecordEvent;
        _matchClient.OpponentReconnected -= RecordEvent;

        _notificationClient.RaiseOpponentReconnected(CreateOpponentConnection());

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void MatchTakenOver_Subscribed_ReceivesTheNotification()
    {
        _matchClient.MatchTakenOver += RecordEvent;

        _notificationClient.RaiseMatchTakenOver();

        Assert.Same(EventArgs.Empty, _receivedEventArgs);
    }

    [Fact]
    public void MatchTakenOver_Unsubscribed_IgnoresTheNotification()
    {
        _matchClient.MatchTakenOver += RecordEvent;
        _matchClient.MatchTakenOver -= RecordEvent;

        _notificationClient.RaiseMatchTakenOver();

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void DrawOffered_Subscribed_ReceivesTheNotification()
    {
        DrawEventArgs draw = CreateDraw();
        _matchClient.DrawOffered += RecordEvent;

        _notificationClient.RaiseDrawOffered(draw);

        Assert.Same(draw, _receivedEventArgs);
    }

    [Fact]
    public void DrawOffered_Unsubscribed_IgnoresTheNotification()
    {
        _matchClient.DrawOffered += RecordEvent;
        _matchClient.DrawOffered -= RecordEvent;

        _notificationClient.RaiseDrawOffered(CreateDraw());

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void DrawRejected_Subscribed_ReceivesTheNotification()
    {
        DrawEventArgs draw = CreateDraw();
        _matchClient.DrawRejected += RecordEvent;

        _notificationClient.RaiseDrawRejected(draw);

        Assert.Same(draw, _receivedEventArgs);
    }

    [Fact]
    public void DrawRejected_Unsubscribed_IgnoresTheNotification()
    {
        _matchClient.DrawRejected += RecordEvent;
        _matchClient.DrawRejected -= RecordEvent;

        _notificationClient.RaiseDrawRejected(CreateDraw());

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void DrawOfferExpired_Subscribed_ReceivesTheNotification()
    {
        DrawEventArgs draw = CreateDraw();
        _matchClient.DrawOfferExpired += RecordEvent;

        _notificationClient.RaiseDrawOfferExpired(draw);

        Assert.Same(draw, _receivedEventArgs);
    }

    [Fact]
    public void DrawOfferExpired_Unsubscribed_IgnoresTheNotification()
    {
        _matchClient.DrawOfferExpired += RecordEvent;
        _matchClient.DrawOfferExpired -= RecordEvent;

        _notificationClient.RaiseDrawOfferExpired(CreateDraw());

        Assert.Null(_receivedEventArgs);
    }

    private static ParticipationEndedEventArgs CreateDeparture()
    {
        return new ParticipationEndedEventArgs
        {
            MatchId = MatchId,
            EndReason = EndedMatchReason.Abandonment,
            DepartingTurnOrder = SecondTurn,
            ActivePlayerCount = TwoActivePlayers,
            IsRanked = true,
            NextTurnOrder = FirstTurn,
            NextMoveNumber = ThirdMoveNumber,
            MoveCount = default,
            PlayedSeconds = default,
            Standings = [],
        };
    }

    private static MatchEndedEventArgs CreateEnding()
    {
        return new MatchEndedEventArgs
        {
            MatchId = MatchId,
            EndReason = EndedMatchReason.Goal,
            DecidingTurnOrder = FirstTurn,
            IsRanked = true,
            MoveCount = default,
            PlayedSeconds = default,
            Standings = [],
        };
    }

    private static PawnMovedEventArgs CreatePawnMove()
    {
        return new PawnMovedEventArgs
        {
            MatchId = MatchId,
            MoverNickname = RivalNickname,
            ToSquare = TargetSquare,
            NextTurnOrder = FirstTurn,
            NextMoveNumber = ThirdMoveNumber,
            RemainingClockMilliseconds = null,
        };
    }

    private static WallPlacedEventArgs CreatePlacedWall()
    {
        return new WallPlacedEventArgs
        {
            MatchId = MatchId,
            PlacerNickname = RivalNickname,
            Groove = CenterGroove,
            Orientation = PlacedWallOrientation.Vertical,
            RemainingWalls = default,
            NextTurnOrder = FirstTurn,
            NextMoveNumber = ThirdMoveNumber,
            RemainingClockMilliseconds = null,
        };
    }

    private static OpponentConnectionEventArgs CreateOpponentConnection()
    {
        return new OpponentConnectionEventArgs
        {
            MatchId = MatchId,
            TurnOrder = SecondTurn,
        };
    }

    private static DrawEventArgs CreateDraw()
    {
        return new DrawEventArgs
        {
            MatchId = MatchId,
            OffererTurnOrder = SecondTurn,
        };
    }

    private static PawnMoveSummary Summarize(PawnMove pawnMove)
    {
        return (pawnMove.MatchId, pawnMove.MoveNumber, pawnMove.ToSquare);
    }

    private static WallSummary Summarize(WallPlacement wall)
    {
        return (wall.MatchId, wall.MoveNumber, wall.Groove, wall.Orientation);
    }

    private void RecordEvent(object? sender, EventArgs e)
    {
        _receivedEventArgs = e;
    }
}
