using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Contracts.Matches;
using Bastion.Contracts.Notifications;
using Bastion.Contracts.Sessions;
using Bastion.Domain.Common;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Matches.Draws;
using Bastion.Server.Application.Matches.Moves;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Matches;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using Xunit;
using DepartureSummary = (int MatchId, Bastion.Contracts.Matches.MatchEndReason EndReason, byte DepartingTurnOrder, int ActivePlayerCount, bool IsRanked, byte NextTurnOrder, short NextMoveNumber, int MoveCount, int PlayedSeconds, System.DateTime OccurredAt);
using DomainAbandonmentPreview = Bastion.Domain.Matches.AbandonmentPreview;
using DomainBoardCoordinates = Bastion.Domain.Matches.BoardCoordinates;
using DomainDrawRejection = Bastion.Domain.Matches.DrawOfferRejection;
using DomainDrawRejectionReason = Bastion.Domain.Matches.DrawOfferRejectionReason;
using DomainEndReason = Bastion.Domain.Matches.MatchEndReason;
using DomainMatch = Bastion.Domain.Matches.Match;
using DomainMatchEntrant = Bastion.Domain.Matches.MatchEntrant;
using DomainMatchFormat = Bastion.Domain.Matches.MatchFormat;
using DomainMatchSnapshot = Bastion.Server.Application.Matches.Connection.MatchSnapshot;
using DomainPawnMove = Bastion.Domain.Matches.PawnMove;
using DomainResult = Bastion.Domain.Matches.ParticipationResult;
using DomainWall = Bastion.Domain.Matches.Wall;
using DomainWallOrientation = Bastion.Domain.Matches.WallOrientation;
using DomainWallPlacement = Bastion.Domain.Matches.WallPlacement;
using DomainWallRejectionReason = Bastion.Domain.Matches.WallRejectionReason;
using EndingSummary = (int MatchId, Bastion.Contracts.Matches.MatchEndReason EndReason, byte DecidingTurnOrder, bool IsRanked, int MoveCount, int PlayedSeconds, System.DateTime OccurredAt);
using FormatSummary = (int MatchId, byte BoardSize, byte WallsPerPlayer, byte ClockMinutes);
using MoveSummary = (short MoveNumber, byte TurnOrder, bool IsWall, string? Groove, Bastion.Contracts.Matches.WallOrientation Orientation);
using PlayerSummary = (byte TurnOrder, string? Nickname, short? EloRating, string? Square, byte RemainingWalls, int? RemainingClockMilliseconds, bool HasEnded, bool IsConnected, int DisconnectedMilliseconds);
using PreviewSummary = (bool IsRanked, short? InitialElo, short? FinalElo, byte? Placement, int ActivePlayerCount);
using StandingSummary = (byte TurnOrder, Bastion.Contracts.Matches.ParticipationResult? Result, byte? Placement, Bastion.Contracts.Matches.MatchEndReason? EndReason, short? InitialElo, short? FinalElo, byte RemainingWalls);
using TurnSummary = (byte CurrentTurnOrder, short NextMoveNumber, int TurnElapsedMilliseconds);

namespace Bastion.Server.Host.Tests.Matches;

public sealed class TestMatchService
{
    private const string SessionToken = "open-session-token";
    private const string IncidentId = "closure-incident-17";
    private const string FirstNickname = "marta_muros";
    private const string SecondNickname = "pedro_paredes";
    private const string DestinationSquare = "e5";
    private const string WallGroove = "c4";
    private const string FirstSquareAfterOpening = "e2";
    private const string SecondStartingSquare = "e9";
    private const string FirstWallGroove = "g5";
    private const string SecondWallGroove = "a5";
    private const int MatchId = 41;
    private const int FirstAccountId = 4;
    private const int SecondAccountId = 5;
    private const short FirstElo = 1012;
    private const short SecondElo = 988;
    private const short FinalFirstElo = 1028;
    private const short FinalSecondElo = 972;
    private const short MoveNumber = 7;
    private const short FirstMoveNumber = 1;
    private const short SecondMoveNumber = 2;
    private const short ThirdMoveNumber = 3;
    private const short MoveNumberAfterOpening = 4;
    private const short NextMoveNumber = 8;
    private const byte FirstTurnOrder = 1;
    private const byte SecondTurnOrder = 2;
    private const byte ThirdTurnOrder = 3;
    private const byte FourthTurnOrder = 4;
    private const byte ClockMinutes = 5;
    private const byte ClassicWalls = 10;
    private const byte WallsAfterOneWall = 9;
    private const byte FirstPlacement = 1;
    private const byte SecondPlacement = 2;
    private const byte NoWallsLeft = 0;
    private const byte ThreeWallsLeft = 3;
    private const int ThreeActivePlayers = 3;
    private const int MovesLeftBeforeOffer = 3;
    private const int FullMovesBetweenOffers = 5;
    private const int NoMovesLeft = 0;
    private const byte NoOfferer = 0;
    private const int NoTime = 0;
    private const int FirstMoveSecond = 13;
    private const int SecondMoveSecond = 33;
    private const int ThirdMoveSecond = 38;
    private const int DrawOfferSecond = 40;
    private const int DisconnectionSecond = 50;
    private const int SnapshotSecond = 57;
    private const int LateDisconnectionSecond = 60;
    private const int AbandonmentSecond = 20;
    private const int EarlySnapshotSeconds = 3;
    private const int FirstClockAfterOpening = 285000;
    private const int SecondClockAfterOpening = 280000;
    private const int TurnElapsedAfterOpening = 19000;
    private const int SecondAwayMilliseconds = 7000;
    private const int EndedMoveCount = 31;
    private const int EndedPlayedSeconds = 412;
    private const short DepartureNextMoveNumber = 12;
    private const int DepartureMoveCount = 11;
    private const int DeparturePlayedSeconds = 95;
    private const int ClosestColumnIndex = 0;
    private const int CenterColumnIndex = 4;
    private const int FarColumnIndex = 6;
    private const int SecondRowIndex = 1;
    private const int MiddleRowIndex = 4;
    private const int NoCalls = 0;
    private const int OneCall = 1;
    private const WallOrientation UnknownOrientation = (WallOrientation)99;
    private const DomainWallRejectionReason UnknownWallRejection = (DomainWallRejectionReason)99;
    private const DomainDrawRejectionReason UnknownDrawRejection = (DomainDrawRejectionReason)99;
    private const DomainEndReason UnknownEndReason = (DomainEndReason)99;
    private const DomainResult UnknownResult = (DomainResult)99;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _startedAt = new(2026, 12, 9, 17, 50, 0, DateTimeKind.Utc);
    private static readonly DateTime _takenAt = _startedAt.AddSeconds(SnapshotSecond);

    private static readonly PawnMove _pawnMove = new()
    {
        MatchId = MatchId,
        MoveNumber = MoveNumber,
        ToSquare = DestinationSquare,
    };

    private static readonly WallPlacement _wall = new()
    {
        MatchId = MatchId,
        MoveNumber = MoveNumber,
        Groove = WallGroove,
        Orientation = WallOrientation.Vertical,
    };

    private readonly FakeMatchAbandonmentService _matchAbandonmentService = new();
    private readonly FakeMatchMoveService _matchMoveService = new();
    private readonly FakeMatchConnectionService _matchConnectionService = new();
    private readonly FakeMatchDrawService _matchDrawService = new();
    private readonly FakeMatchGate _matchGate = new();
    private readonly MatchService _matchService;

    public TestMatchService()
    {
        var clock = new FixedTimeProvider(_now);
        _matchService = new MatchService(
            _matchAbandonmentService,
            _matchMoveService,
            _matchConnectionService,
            _matchDrawService,
            clock,
            _matchGate);
    }

    public static TheoryData<WallOrientation, DomainWallOrientation> RequestedOrientations => new()
    {
        { WallOrientation.Horizontal, DomainWallOrientation.Horizontal },
        { WallOrientation.Vertical, DomainWallOrientation.Vertical },
    };

    public static TheoryData<DomainWallOrientation, WallOrientation> StoredOrientations => new()
    {
        { DomainWallOrientation.Horizontal, WallOrientation.Horizontal },
        { DomainWallOrientation.Vertical, WallOrientation.Vertical },
    };

    public static TheoryData<DomainWallRejectionReason, WallRejectionReason> WallRejections => new()
    {
        { DomainWallRejectionReason.NoWallsLeft, WallRejectionReason.NoWallsLeft },
        { DomainWallRejectionReason.OutOfBoard, WallRejectionReason.OutOfBoard },
        { DomainWallRejectionReason.GrooveTaken, WallRejectionReason.GrooveTaken },
        { DomainWallRejectionReason.WouldBlockPlayer, WallRejectionReason.WouldBlockPlayer },
    };

    public static TheoryData<DomainDrawRejectionReason, DrawOfferRejectionReason> DrawRejections => new()
    {
        { DomainDrawRejectionReason.NotTwoPlayers, DrawOfferRejectionReason.NotTwoPlayers },
        { DomainDrawRejectionReason.AlreadyOffered, DrawOfferRejectionReason.AlreadyOffered },
        { DomainDrawRejectionReason.TooSoon, DrawOfferRejectionReason.TooSoon },
    };

    public static TheoryData<DomainEndReason, MatchEndReason> EndReasons => new()
    {
        { DomainEndReason.Goal, MatchEndReason.Goal },
        { DomainEndReason.Timeout, MatchEndReason.Timeout },
        { DomainEndReason.Resignation, MatchEndReason.Resignation },
        { DomainEndReason.Draw, MatchEndReason.Draw },
        { DomainEndReason.Abandonment, MatchEndReason.Abandonment },
    };

    public static TheoryData<DomainResult, ParticipationResult> Results => new()
    {
        { DomainResult.Won, ParticipationResult.Won },
        { DomainResult.Lost, ParticipationResult.Lost },
        { DomainResult.Draw, ParticipationResult.Draw },
    };

    [Fact]
    public void AbandonMatch_MatchId_AbandonsWithSameTokenMatchAndClockTime()
    {
        _matchService.AbandonMatch(SessionToken, MatchId);

        Assert.Equal((SessionToken, MatchId, _now, OneCall), SummarizeAbandonmentRequest(_matchAbandonmentService.AbandonCallCount));
    }

    [Fact]
    public void AbandonMatch_MatchId_RunsInsideGateOfSameMatch()
    {
        _matchService.AbandonMatch(SessionToken, MatchId);

        Assert.Equal((MatchId, OneCall), SummarizeGate());
    }

    [Fact]
    public void AbandonMatch_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action abandonMatch = () => _matchService.AbandonMatch(null, MatchId);

        Assert.Throws<FaultException<InvalidSessionFault>>(abandonMatch);
    }

    [Fact]
    public void AbandonMatch_InvalidSession_ThrowsInvalidSessionFault()
    {
        _matchAbandonmentService.Failure = new InvalidSessionException();

        Action abandonMatch = () => _matchService.AbandonMatch(SessionToken, MatchId);

        Assert.Throws<FaultException<InvalidSessionFault>>(abandonMatch);
    }

    [Fact]
    public void AbandonMatch_MatchNotJoined_ThrowsMatchNotJoinedFault()
    {
        _matchAbandonmentService.Failure = new MatchNotJoinedException();

        Action abandonMatch = () => _matchService.AbandonMatch(SessionToken, MatchId);

        Assert.Throws<FaultException<MatchNotJoinedFault>>(abandonMatch);
    }

    [Fact]
    public void AbandonMatch_MatchRepositoryFailure_ThrowsUntypedFault()
    {
        _matchAbandonmentService.Failure = new MatchRepositoryException();

        Action abandonMatch = () => _matchService.AbandonMatch(SessionToken, MatchId);

        Assert.Throws<FaultException>(abandonMatch);
    }

    [Fact]
    public void AbandonMatch_ClosurePending_ThrowsUntypedFault()
    {
        _matchAbandonmentService.Failure = new MatchClosurePendingException(IncidentId);

        Action abandonMatch = () => _matchService.AbandonMatch(SessionToken, MatchId);

        Assert.Throws<FaultException>(abandonMatch);
    }

    [Fact]
    public void AbandonMatch_ClosurePending_ShowsIncidentId()
    {
        _matchAbandonmentService.Failure = new MatchClosurePendingException(IncidentId);
        Action abandonMatch = () => _matchService.AbandonMatch(SessionToken, MatchId);

        Exception? exception = Record.Exception(abandonMatch);

        Assert.Contains(IncidentId, exception?.Message);
    }

    [Fact]
    public void AbandonMatch_DatabaseFailure_ThrowsUntypedFault()
    {
        _matchAbandonmentService.Failure = new FakeDbException();

        Action abandonMatch = () => _matchService.AbandonMatch(SessionToken, MatchId);

        Assert.Throws<FaultException>(abandonMatch);
    }

    [Fact]
    public void AbandonMatch_DatabaseFailure_KeepsDatabaseMessageOut()
    {
        _matchAbandonmentService.Failure = new FakeDbException();
        Action abandonMatch = () => _matchService.AbandonMatch(SessionToken, MatchId);

        Exception? exception = Record.Exception(abandonMatch);

        Assert.DoesNotContain(FakeDbException.UnreachableDatabaseMessage, exception?.Message);
    }

    [Fact]
    public void PreviewAbandonment_MatchId_PreviewsWithSameTokenMatchAndClockTime()
    {
        _matchService.PreviewAbandonment(SessionToken, MatchId);

        Assert.Equal((SessionToken, MatchId, _now, OneCall), SummarizeAbandonmentRequest(_matchAbandonmentService.PreviewCallCount));
    }

    [Fact]
    public void PreviewAbandonment_MatchId_RunsInsideGateOfSameMatch()
    {
        _matchService.PreviewAbandonment(SessionToken, MatchId);

        Assert.Equal((MatchId, OneCall), SummarizeGate());
    }

    [Fact]
    public void PreviewAbandonment_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action previewAbandonment = () => _matchService.PreviewAbandonment(null, MatchId);

        Assert.Throws<FaultException<InvalidSessionFault>>(previewAbandonment);
    }

    [Fact]
    public void PreviewAbandonment_InvalidSession_ThrowsInvalidSessionFault()
    {
        _matchAbandonmentService.Failure = new InvalidSessionException();

        Action previewAbandonment = () => _matchService.PreviewAbandonment(SessionToken, MatchId);

        Assert.Throws<FaultException<InvalidSessionFault>>(previewAbandonment);
    }

    [Fact]
    public void PreviewAbandonment_MatchNotJoined_ThrowsMatchNotJoinedFault()
    {
        _matchAbandonmentService.Failure = new MatchNotJoinedException();

        Action previewAbandonment = () => _matchService.PreviewAbandonment(SessionToken, MatchId);

        Assert.Throws<FaultException<MatchNotJoinedFault>>(previewAbandonment);
    }

    [Fact]
    public void PreviewAbandonment_MatchRepositoryFailure_ThrowsUntypedFault()
    {
        _matchAbandonmentService.Failure = new MatchRepositoryException();

        Action previewAbandonment = () => _matchService.PreviewAbandonment(SessionToken, MatchId);

        Assert.Throws<FaultException>(previewAbandonment);
    }

    [Fact]
    public void PreviewAbandonment_RankedPreview_ReturnsSameEloPlacementAndPlayers()
    {
        _matchAbandonmentService.PreviewAnswer = new DomainAbandonmentPreview
        {
            IsRanked = true,
            InitialElo = FirstElo,
            FinalElo = FinalFirstElo,
            Placement = SecondPlacement,
            ActivePlayerCount = ThreeActivePlayers,
        };
        var expectedPreview = new PreviewSummary(true, FirstElo, FinalFirstElo, SecondPlacement, ThreeActivePlayers);

        AbandonmentPreview preview = _matchService.PreviewAbandonment(SessionToken, MatchId);

        Assert.Equal(expectedPreview, SummarizePreview(preview));
    }

    [Fact]
    public void MovePawn_PawnMove_MovesWithSameTokenMoveAndClockTime()
    {
        var expectedMove = new ChosenPawnMove(MatchId, MoveNumber, DestinationSquare);

        _matchService.MovePawn(SessionToken, _pawnMove);

        Assert.Equal((SessionToken, expectedMove, _now, OneCall), SummarizePawnRequest());
    }

    [Fact]
    public void MovePawn_NullSquare_MovesToEmptySquare()
    {
        var pawnMove = new PawnMove { MatchId = MatchId, MoveNumber = MoveNumber };

        _matchService.MovePawn(SessionToken, pawnMove);

        Assert.Equal(string.Empty, _matchMoveService.ReceivedPawnMove.DestinationSquare);
    }

    [Fact]
    public void MovePawn_PawnMove_RunsInsideGateOfSameMatch()
    {
        _matchService.MovePawn(SessionToken, _pawnMove);

        Assert.Equal((MatchId, OneCall), SummarizeGate());
    }

    [Fact]
    public void MovePawn_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action movePawn = () => _matchService.MovePawn(null, _pawnMove);

        Assert.Throws<FaultException<InvalidSessionFault>>(movePawn);
    }

    [Fact]
    public void MovePawn_NullPawnMove_ThrowsIllegalMoveFault()
    {
        Action movePawn = () => _matchService.MovePawn(SessionToken, null);

        Assert.Throws<FaultException<IllegalMoveFault>>(movePawn);
    }

    [Fact]
    public void MovePawn_InvalidSession_ThrowsInvalidSessionFault()
    {
        _matchMoveService.Failure = new InvalidSessionException();

        Action movePawn = () => _matchService.MovePawn(SessionToken, _pawnMove);

        Assert.Throws<FaultException<InvalidSessionFault>>(movePawn);
    }

    [Fact]
    public void MovePawn_MatchNotJoined_ThrowsMatchNotJoinedFault()
    {
        _matchMoveService.Failure = new MatchNotJoinedException();

        Action movePawn = () => _matchService.MovePawn(SessionToken, _pawnMove);

        Assert.Throws<FaultException<MatchNotJoinedFault>>(movePawn);
    }

    [Fact]
    public void MovePawn_NotYourTurn_ThrowsSameTurnAndMoveNumber()
    {
        _matchMoveService.Failure = new NotYourTurnException(SecondTurnOrder, NextMoveNumber);
        Action movePawn = () => _matchService.MovePawn(SessionToken, _pawnMove);

        Exception? exception = Record.Exception(movePawn);

        var rejection = exception as FaultException<NotYourTurnFault>;
        Assert.Equal((SecondTurnOrder, NextMoveNumber), (rejection?.Detail.CurrentTurnOrder, rejection?.Detail.NextMoveNumber));
    }

    [Fact]
    public void MovePawn_IllegalMove_ThrowsIllegalMoveFault()
    {
        _matchMoveService.Failure = new IllegalMoveException();

        Action movePawn = () => _matchService.MovePawn(SessionToken, _pawnMove);

        Assert.Throws<FaultException<IllegalMoveFault>>(movePawn);
    }

    [Fact]
    public void MovePawn_MatchRepositoryFailure_ThrowsUntypedFault()
    {
        _matchMoveService.Failure = new MatchRepositoryException();

        Action movePawn = () => _matchService.MovePawn(SessionToken, _pawnMove);

        Assert.Throws<FaultException>(movePawn);
    }

    [Fact]
    public void MovePawn_ClosurePending_ThrowsUntypedFault()
    {
        _matchMoveService.Failure = new MatchClosurePendingException(IncidentId);

        Action movePawn = () => _matchService.MovePawn(SessionToken, _pawnMove);

        Assert.Throws<FaultException>(movePawn);
    }

    [Theory]
    [MemberData(nameof(RequestedOrientations))]
    public void PlaceWall_Orientation_AsksForItsDomainOrientation(
        WallOrientation orientation,
        DomainWallOrientation expectedOrientation)
    {
        var wall = new WallPlacement { MatchId = MatchId, MoveNumber = MoveNumber, Groove = WallGroove, Orientation = orientation };

        _matchService.PlaceWall(SessionToken, wall);

        Assert.Equal(expectedOrientation, _matchMoveService.ReceivedWall.Orientation);
    }

    [Fact]
    public void PlaceWall_Wall_PlacesWithSameTokenWallAndClockTime()
    {
        var expectedWall = new ChosenWall
        {
            MatchId = MatchId,
            MoveNumber = MoveNumber,
            Groove = WallGroove,
            Orientation = DomainWallOrientation.Vertical,
        };

        _matchService.PlaceWall(SessionToken, _wall);

        Assert.Equal((SessionToken, expectedWall, _now, OneCall), SummarizeWallRequest());
    }

    [Fact]
    public void PlaceWall_NullGroove_PlacesInEmptyGroove()
    {
        var wall = new WallPlacement { MatchId = MatchId, MoveNumber = MoveNumber, Orientation = WallOrientation.Vertical };

        _matchService.PlaceWall(SessionToken, wall);

        Assert.Equal(string.Empty, _matchMoveService.ReceivedWall.Groove);
    }

    [Fact]
    public void PlaceWall_Wall_RunsInsideGateOfSameMatch()
    {
        _matchService.PlaceWall(SessionToken, _wall);

        Assert.Equal((MatchId, OneCall), SummarizeGate());
    }

    [Fact]
    public void PlaceWall_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action placeWall = () => _matchService.PlaceWall(null, _wall);

        Assert.Throws<FaultException<InvalidSessionFault>>(placeWall);
    }

    [Fact]
    public void PlaceWall_NullWall_ThrowsOutOfBoardRejection()
    {
        Action placeWall = () => _matchService.PlaceWall(SessionToken, null);

        Assert.Equal(WallRejectionReason.OutOfBoard, RecordWallRejectionReason(placeWall));
    }

    [Fact]
    public void PlaceWall_UnknownOrientation_ThrowsOutOfBoardRejection()
    {
        var wall = new WallPlacement { MatchId = MatchId, MoveNumber = MoveNumber, Groove = WallGroove, Orientation = UnknownOrientation };

        Action placeWall = () => _matchService.PlaceWall(SessionToken, wall);

        Assert.Equal(WallRejectionReason.OutOfBoard, RecordWallRejectionReason(placeWall));
    }

    [Fact]
    public void PlaceWall_InvalidSession_ThrowsInvalidSessionFault()
    {
        _matchMoveService.Failure = new InvalidSessionException();

        Action placeWall = () => _matchService.PlaceWall(SessionToken, _wall);

        Assert.Throws<FaultException<InvalidSessionFault>>(placeWall);
    }

    [Fact]
    public void PlaceWall_NotYourTurn_ThrowsNotYourTurnFault()
    {
        _matchMoveService.Failure = new NotYourTurnException(SecondTurnOrder, NextMoveNumber);

        Action placeWall = () => _matchService.PlaceWall(SessionToken, _wall);

        Assert.Throws<FaultException<NotYourTurnFault>>(placeWall);
    }

    [Theory]
    [MemberData(nameof(WallRejections))]
    public void PlaceWall_IllegalWall_ThrowsSameReason(
        DomainWallRejectionReason reason,
        WallRejectionReason expectedReason)
    {
        _matchMoveService.Failure = new IllegalWallException(reason, blockedTurnOrder: null);

        Action placeWall = () => _matchService.PlaceWall(SessionToken, _wall);

        Assert.Equal(expectedReason, RecordWallRejectionReason(placeWall));
    }

    [Fact]
    public void PlaceWall_WallWouldBlockPlayer_ThrowsBlockedTurnOrder()
    {
        _matchMoveService.Failure = new IllegalWallException(DomainWallRejectionReason.WouldBlockPlayer, SecondTurnOrder);
        Action placeWall = () => _matchService.PlaceWall(SessionToken, _wall);

        Exception? exception = Record.Exception(placeWall);

        var rejection = exception as FaultException<IllegalWallFault>;
        Assert.Equal(SecondTurnOrder, rejection?.Detail.BlockedTurnOrder);
    }

    [Fact]
    public void PlaceWall_UnknownWallRejection_ThrowsArgumentOutOfRangeException()
    {
        _matchMoveService.Failure = new IllegalWallException(UnknownWallRejection, blockedTurnOrder: null);

        Action placeWall = () => _matchService.PlaceWall(SessionToken, _wall);

        Assert.Throws<ArgumentOutOfRangeException>(placeWall);
    }

    [Fact]
    public void PlaceWall_MatchRepositoryFailure_ThrowsUntypedFault()
    {
        _matchMoveService.Failure = new MatchRepositoryException();

        Action placeWall = () => _matchService.PlaceWall(SessionToken, _wall);

        Assert.Throws<FaultException>(placeWall);
    }

    [Fact]
    public void FindOngoingMatch_SessionToken_FindsWithSameTokenAndClockTime()
    {
        _matchService.FindOngoingMatch(SessionToken);

        Assert.Equal((SessionToken, _now, OneCall), SummarizeFindRequest());
    }

    [Fact]
    public void FindOngoingMatch_SessionToken_RunsOutsideAnyGate()
    {
        _matchService.FindOngoingMatch(SessionToken);

        Assert.Equal(NoCalls, _matchGate.RunCallCount);
    }

    [Fact]
    public void FindOngoingMatch_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action findOngoingMatch = () => _matchService.FindOngoingMatch(null);

        Assert.Throws<FaultException<InvalidSessionFault>>(findOngoingMatch);
    }

    [Fact]
    public void FindOngoingMatch_InvalidSession_ThrowsInvalidSessionFault()
    {
        _matchConnectionService.Failure = new InvalidSessionException();

        Action findOngoingMatch = () => _matchService.FindOngoingMatch(SessionToken);

        Assert.Throws<FaultException<InvalidSessionFault>>(findOngoingMatch);
    }

    [Fact]
    public void FindOngoingMatch_MatchRepositoryFailure_ThrowsUntypedFault()
    {
        _matchConnectionService.Failure = new MatchRepositoryException();

        Action findOngoingMatch = () => _matchService.FindOngoingMatch(SessionToken);

        Assert.Throws<FaultException>(findOngoingMatch);
    }

    [Fact]
    public void FindOngoingMatch_NoMatch_ReturnsNotFoundWithoutSnapshot()
    {
        OngoingMatch ongoingMatch = _matchService.FindOngoingMatch(SessionToken);

        Assert.Equal((false, null), (ongoingMatch.IsFound, ongoingMatch.Snapshot));
    }

    [Fact]
    public void FindOngoingMatch_OngoingMatch_ReturnsFoundWithSameMatchId()
    {
        _matchConnectionService.OngoingAnswer = Lookup.Found(CreateSnapshot(StartClassicMatch()));

        OngoingMatch ongoingMatch = _matchService.FindOngoingMatch(SessionToken);

        Assert.Equal((true, MatchId), (ongoingMatch.IsFound, ongoingMatch.Snapshot?.MatchId));
    }

    [Fact]
    public void RejoinMatch_MatchId_RejoinsWithSameTokenMatchAndClockTime()
    {
        _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal((SessionToken, MatchId, _now, OneCall), SummarizeRejoinRequest());
    }

    [Fact]
    public void RejoinMatch_MatchId_RunsInsideGateOfSameMatch()
    {
        _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal((MatchId, OneCall), SummarizeGate());
    }

    [Fact]
    public void RejoinMatch_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action rejoinMatch = () => _matchService.RejoinMatch(null, MatchId);

        Assert.Throws<FaultException<InvalidSessionFault>>(rejoinMatch);
    }

    [Fact]
    public void RejoinMatch_InvalidSession_ThrowsInvalidSessionFault()
    {
        _matchConnectionService.Failure = new InvalidSessionException();

        Action rejoinMatch = () => _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Throws<FaultException<InvalidSessionFault>>(rejoinMatch);
    }

    [Fact]
    public void RejoinMatch_MatchNotJoined_ThrowsMatchNotJoinedFault()
    {
        _matchConnectionService.Failure = new MatchNotJoinedException();

        Action rejoinMatch = () => _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Throws<FaultException<MatchNotJoinedFault>>(rejoinMatch);
    }

    [Fact]
    public void RejoinMatch_MatchRepositoryFailure_ThrowsUntypedFault()
    {
        _matchConnectionService.Failure = new MatchRepositoryException();

        Action rejoinMatch = () => _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Throws<FaultException>(rejoinMatch);
    }

    [Fact]
    public void RejoinMatch_ClosurePending_ThrowsUntypedFault()
    {
        _matchConnectionService.Failure = new MatchClosurePendingException(IncidentId);

        Action rejoinMatch = () => _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Throws<FaultException>(rejoinMatch);
    }

    [Fact]
    public void RejoinMatch_PlayedMatch_ReturnsSameMatchBoardAndFormat()
    {
        _matchConnectionService.RejoinAnswer = CreateSnapshot(PlayOpening());
        var expectedFormat = new FormatSummary(MatchId, FakeGameModes.ClassicBoardSize, ClassicWalls, ClockMinutes);

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(expectedFormat, SummarizeFormat(snapshot));
    }

    [Fact]
    public void RejoinMatch_PlayedMatch_ReturnsPlayersInTurnOrder()
    {
        _matchConnectionService.RejoinAnswer = CreateSnapshot(PlayOpening());
        PlayerSummary[] expectedPlayers =
        [
            (FirstTurnOrder, FirstNickname, FirstElo, FirstSquareAfterOpening, WallsAfterOneWall, FirstClockAfterOpening, false, true, NoTime),
            (SecondTurnOrder, SecondNickname, SecondElo, SecondStartingSquare, WallsAfterOneWall, SecondClockAfterOpening, false, false, SecondAwayMilliseconds),
        ];

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(expectedPlayers, SummarizePlayers(snapshot));
    }

    [Fact]
    public void RejoinMatch_PlayedMatch_ReturnsMovesInOrder()
    {
        _matchConnectionService.RejoinAnswer = CreateSnapshot(PlayOpening());
        MoveSummary[] expectedMoves =
        [
            (FirstMoveNumber, FirstTurnOrder, false, null, WallOrientation.Horizontal),
            (SecondMoveNumber, SecondTurnOrder, true, FirstWallGroove, WallOrientation.Vertical),
            (ThirdMoveNumber, FirstTurnOrder, true, SecondWallGroove, WallOrientation.Vertical),
        ];

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(expectedMoves, SummarizeMoves(snapshot));
    }

    [Fact]
    public void RejoinMatch_PlayedMatch_ReturnsTurnAndElapsedTime()
    {
        _matchConnectionService.RejoinAnswer = CreateSnapshot(PlayOpening());
        var expectedTurn = new TurnSummary(SecondTurnOrder, MoveNumberAfterOpening, TurnElapsedAfterOpening);

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(expectedTurn, (snapshot.CurrentTurnOrder, snapshot.NextMoveNumber, snapshot.TurnElapsedMilliseconds));
    }

    [Fact]
    public void RejoinMatch_PendingDrawOffer_ReturnsOffererAndOwnMovesLeft()
    {
        _matchConnectionService.RejoinAnswer = CreateSnapshot(PlayOpening());

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal((FirstTurnOrder, FullMovesBetweenOffers), (snapshot.PendingDrawOffererTurnOrder, snapshot.DrawMovesLeft));
    }

    [Fact]
    public void RejoinMatch_NoDrawOffer_ReturnsNoOffererAndNoMovesLeft()
    {
        _matchConnectionService.RejoinAnswer = CreateSnapshot(StartClassicMatch());

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal((NoOfferer, NoMovesLeft), (snapshot.PendingDrawOffererTurnOrder, snapshot.DrawMovesLeft));
    }

    [Theory]
    [MemberData(nameof(StoredOrientations))]
    public void RejoinMatch_StoredWallOrientation_ReturnsSameOrientation(
        DomainWallOrientation orientation,
        WallOrientation expectedOrientation)
    {
        DomainMatch match = StartClassicMatch();
        PlaceFirstWall(match, orientation);
        _matchConnectionService.RejoinAnswer = CreateSnapshot(match);

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(expectedOrientation, snapshot.Moves?.Single().Orientation);
    }

    [Fact]
    public void RejoinMatch_SnapshotBeforeTurnStart_ReturnsNoElapsedTime()
    {
        DateTime earlyTakenAt = _startedAt.AddSeconds(-EarlySnapshotSeconds);
        _matchConnectionService.RejoinAnswer = CreateSnapshot(StartClassicMatch()) with { TakenAt = earlyTakenAt };

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(NoTime, snapshot.TurnElapsedMilliseconds);
    }

    [Fact]
    public void RejoinMatch_FinishedMatch_ReturnsNoElapsedTime()
    {
        DomainMatch match = StartClassicMatch();
        match.Abandon(FirstAccountId, _startedAt.AddSeconds(AbandonmentSecond));
        _matchConnectionService.RejoinAnswer = CreateSnapshot(match);

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(NoTime, snapshot.TurnElapsedMilliseconds);
    }

    [Fact]
    public void RejoinMatch_DisconnectionAfterSnapshot_ReturnsNoTimeAway()
    {
        DomainMatch match = StartClassicMatch();
        match.Disconnect(SecondAccountId, _startedAt.AddSeconds(LateDisconnectionSecond));
        _matchConnectionService.RejoinAnswer = CreateSnapshot(match);

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(NoTime, snapshot.Players?.Last().DisconnectedMilliseconds);
    }

    [Fact]
    public void RejoinMatch_ReconnectedPlayer_ReturnsNoTimeAway()
    {
        DomainMatch match = StartClassicMatch();
        match.Disconnect(SecondAccountId, _startedAt.AddSeconds(DisconnectionSecond));
        match.Reconnect(SecondAccountId);
        _matchConnectionService.RejoinAnswer = CreateSnapshot(match);

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(NoTime, snapshot.Players?.Last().DisconnectedMilliseconds);
    }

    [Fact]
    public void RejoinMatch_OneWallPlaced_ReturnsWallsPerPlayerOfGameMode()
    {
        DomainMatch match = StartClassicMatch();
        PlaceFirstWall(match, DomainWallOrientation.Vertical);
        _matchConnectionService.RejoinAnswer = CreateSnapshot(match);

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(ClassicWalls, snapshot.WallsPerPlayer);
    }

    [Fact]
    public void RejoinMatch_OffererLeftMatch_ReturnsNoDrawMovesLeft()
    {
        DomainMatch match = StartClassicMatch();
        match.OfferDraw(FirstAccountId, _startedAt.AddSeconds(FirstMoveSecond));
        match.Abandon(FirstAccountId, _startedAt.AddSeconds(AbandonmentSecond));
        _matchConnectionService.RejoinAnswer = CreateSnapshot(match);

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(NoMovesLeft, snapshot.DrawMovesLeft);
    }

    [Fact]
    public void RejoinMatch_UnknownNickname_ReturnsEmptyNickname()
    {
        var nicknames = new Dictionary<int, string> { [FirstAccountId] = FirstNickname };
        _matchConnectionService.RejoinAnswer = CreateSnapshot(StartClassicMatch()) with { NicknamesByAccountId = nicknames };

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(string.Empty, snapshot.Players?.Last().Nickname);
    }

    [Fact]
    public void RejoinMatch_OngoingMatch_ReturnsNoEndingOrDeparture()
    {
        _matchConnectionService.RejoinAnswer = CreateSnapshot(StartClassicMatch());

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal((null, null), (snapshot.Ending, snapshot.OwnDeparture));
    }

    [Fact]
    public void RejoinMatch_EndedMatch_ReturnsSameEnding()
    {
        _matchConnectionService.RejoinAnswer = CreateSnapshot(StartClassicMatch()) with { Ending = CreateEnding(DomainEndReason.Goal) };
        var expectedEnding = new EndingSummary(MatchId, MatchEndReason.Goal, FirstTurnOrder, true, EndedMoveCount, EndedPlayedSeconds, _takenAt);

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(expectedEnding, SummarizeEnding(snapshot.Ending ?? new MatchEndedNotification()));
    }

    [Fact]
    public void RejoinMatch_EndedMatch_ReturnsSameStandingsInOrder()
    {
        _matchConnectionService.RejoinAnswer = CreateSnapshot(StartClassicMatch()) with { Ending = CreateEnding(DomainEndReason.Goal) };
        StandingSummary[] expectedStandings =
        [
            (FirstTurnOrder, ParticipationResult.Won, FirstPlacement, null, FirstElo, FinalFirstElo, ThreeWallsLeft),
            (SecondTurnOrder, ParticipationResult.Lost, SecondPlacement, MatchEndReason.Abandonment, SecondElo, FinalSecondElo, NoWallsLeft),
        ];

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(expectedStandings, SummarizeStandings(snapshot.Ending?.Standings ?? []));
    }

    [Fact]
    public void RejoinMatch_StandingWithoutResult_ReturnsNoResultOrEndReason()
    {
        PlayerStanding standing = CreateStanding(FirstTurnOrder, null) with { EndReason = null };
        MatchEndNotice ending = CreateEnding(DomainEndReason.Goal) with { Standings = [standing] };
        _matchConnectionService.RejoinAnswer = CreateSnapshot(StartClassicMatch()) with { Ending = ending };

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        MatchStanding returnedStanding = snapshot.Ending?.Standings?.Single() ?? new MatchStanding();
        Assert.Equal((null, null), (returnedStanding.Result, returnedStanding.EndReason));
    }

    [Theory]
    [MemberData(nameof(EndReasons))]
    public void RejoinMatch_EndReason_ReturnsSameEndReason(DomainEndReason endReason, MatchEndReason expectedReason)
    {
        _matchConnectionService.RejoinAnswer = CreateSnapshot(StartClassicMatch()) with { Ending = CreateEnding(endReason) };

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(expectedReason, snapshot.Ending?.EndReason);
    }

    [Theory]
    [MemberData(nameof(Results))]
    public void RejoinMatch_Result_ReturnsSameResult(DomainResult result, ParticipationResult expectedResult)
    {
        MatchEndNotice ending = CreateEnding(DomainEndReason.Goal) with { Standings = [CreateStanding(FirstTurnOrder, result)] };
        _matchConnectionService.RejoinAnswer = CreateSnapshot(StartClassicMatch()) with { Ending = ending };

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(expectedResult, snapshot.Ending?.Standings?.Single().Result);
    }

    [Fact]
    public void RejoinMatch_UnknownEndReason_ThrowsArgumentOutOfRangeException()
    {
        _matchConnectionService.RejoinAnswer = CreateSnapshot(StartClassicMatch()) with { Ending = CreateEnding(UnknownEndReason) };

        Action rejoinMatch = () => _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Throws<ArgumentOutOfRangeException>(rejoinMatch);
    }

    [Fact]
    public void RejoinMatch_UnknownResult_ThrowsArgumentOutOfRangeException()
    {
        MatchEndNotice ending = CreateEnding(DomainEndReason.Goal) with { Standings = [CreateStanding(FirstTurnOrder, UnknownResult)] };
        _matchConnectionService.RejoinAnswer = CreateSnapshot(StartClassicMatch()) with { Ending = ending };

        Action rejoinMatch = () => _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Throws<ArgumentOutOfRangeException>(rejoinMatch);
    }

    [Fact]
    public void RejoinMatch_DepartedPlayer_ReturnsSameOwnDeparture()
    {
        _matchConnectionService.RejoinAnswer = CreateSnapshot(StartClassicMatch()) with { OwnDeparture = CreateDeparture() };
        DepartureSummary expectedDeparture = (
            MatchId,
            MatchEndReason.Abandonment,
            ThirdTurnOrder,
            ThreeActivePlayers,
            true,
            FourthTurnOrder,
            DepartureNextMoveNumber,
            DepartureMoveCount,
            DeparturePlayedSeconds,
            _takenAt);

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(expectedDeparture, SummarizeDeparture(snapshot.OwnDeparture ?? new ParticipationEndedNotification()));
    }

    [Fact]
    public void RejoinMatch_DepartedPlayer_ReturnsSameDepartureStandings()
    {
        _matchConnectionService.RejoinAnswer = CreateSnapshot(StartClassicMatch()) with { OwnDeparture = CreateDeparture() };
        StandingSummary[] expectedStandings =
        [
            (ThirdTurnOrder, ParticipationResult.Lost, null, MatchEndReason.Abandonment, FirstElo, FinalFirstElo, ThreeWallsLeft),
        ];

        MatchSnapshot snapshot = _matchService.RejoinMatch(SessionToken, MatchId);

        Assert.Equal(expectedStandings, SummarizeStandings(snapshot.OwnDeparture?.Standings ?? []));
    }

    [Fact]
    public void OfferDraw_MatchId_OffersWithSameTokenMatchAndClockTime()
    {
        _matchService.OfferDraw(SessionToken, MatchId);

        Assert.Equal((SessionToken, MatchId, _now, OneCall), SummarizeOfferRequest());
    }

    [Fact]
    public void OfferDraw_MatchId_RunsInsideGateOfSameMatch()
    {
        _matchService.OfferDraw(SessionToken, MatchId);

        Assert.Equal((MatchId, OneCall), SummarizeGate());
    }

    [Fact]
    public void OfferDraw_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action offerDraw = () => _matchService.OfferDraw(null, MatchId);

        Assert.Throws<FaultException<InvalidSessionFault>>(offerDraw);
    }

    [Fact]
    public void OfferDraw_InvalidSession_ThrowsInvalidSessionFault()
    {
        _matchDrawService.Failure = new InvalidSessionException();

        Action offerDraw = () => _matchService.OfferDraw(SessionToken, MatchId);

        Assert.Throws<FaultException<InvalidSessionFault>>(offerDraw);
    }

    [Fact]
    public void OfferDraw_MatchNotJoined_ThrowsMatchNotJoinedFault()
    {
        _matchDrawService.Failure = new MatchNotJoinedException();

        Action offerDraw = () => _matchService.OfferDraw(SessionToken, MatchId);

        Assert.Throws<FaultException<MatchNotJoinedFault>>(offerDraw);
    }

    [Theory]
    [MemberData(nameof(DrawRejections))]
    public void OfferDraw_Rejected_ThrowsSameReason(
        DomainDrawRejectionReason reason,
        DrawOfferRejectionReason expectedReason)
    {
        _matchDrawService.Failure = new DrawOfferRejectedException(new DomainDrawRejection(reason, NoMovesLeft));

        Action offerDraw = () => _matchService.OfferDraw(SessionToken, MatchId);

        Assert.Equal(expectedReason, RecordDrawRejection(offerDraw)?.Reason);
    }

    [Fact]
    public void OfferDraw_TooSoon_ThrowsSameMovesLeft()
    {
        var rejection = new DomainDrawRejection(DomainDrawRejectionReason.TooSoon, MovesLeftBeforeOffer);
        _matchDrawService.Failure = new DrawOfferRejectedException(rejection);

        Action offerDraw = () => _matchService.OfferDraw(SessionToken, MatchId);

        Assert.Equal(MovesLeftBeforeOffer, RecordDrawRejection(offerDraw)?.MovesLeft);
    }

    [Fact]
    public void OfferDraw_UnknownRejection_ThrowsArgumentOutOfRangeException()
    {
        _matchDrawService.Failure = new DrawOfferRejectedException(new DomainDrawRejection(UnknownDrawRejection, NoMovesLeft));

        Action offerDraw = () => _matchService.OfferDraw(SessionToken, MatchId);

        Assert.Throws<ArgumentOutOfRangeException>(offerDraw);
    }

    [Fact]
    public void OfferDraw_MatchRepositoryFailure_ThrowsUntypedFault()
    {
        _matchDrawService.Failure = new MatchRepositoryException();

        Action offerDraw = () => _matchService.OfferDraw(SessionToken, MatchId);

        Assert.Throws<FaultException>(offerDraw);
    }

    [Fact]
    public void OfferDraw_ClosurePending_ThrowsUntypedFault()
    {
        _matchDrawService.Failure = new MatchClosurePendingException(IncidentId);

        Action offerDraw = () => _matchService.OfferDraw(SessionToken, MatchId);

        Assert.Throws<FaultException>(offerDraw);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RespondToDraw_Answer_RespondsWithSameTokenResponseAndClockTime(bool isAccepted)
    {
        var expectedResponse = new DrawResponse(MatchId, isAccepted);

        _matchService.RespondToDraw(SessionToken, MatchId, isAccepted);

        Assert.Equal((SessionToken, expectedResponse, _now, OneCall), SummarizeResponseRequest());
    }

    [Fact]
    public void RespondToDraw_Answer_RunsInsideGateOfSameMatch()
    {
        _matchService.RespondToDraw(SessionToken, MatchId, isAccepted: true);

        Assert.Equal((MatchId, OneCall), SummarizeGate());
    }

    [Fact]
    public void RespondToDraw_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action respondToDraw = () => _matchService.RespondToDraw(null, MatchId, isAccepted: true);

        Assert.Throws<FaultException<InvalidSessionFault>>(respondToDraw);
    }

    [Fact]
    public void RespondToDraw_InvalidSession_ThrowsInvalidSessionFault()
    {
        _matchDrawService.Failure = new InvalidSessionException();

        Action respondToDraw = () => _matchService.RespondToDraw(SessionToken, MatchId, isAccepted: true);

        Assert.Throws<FaultException<InvalidSessionFault>>(respondToDraw);
    }

    [Fact]
    public void RespondToDraw_MatchNotJoined_ThrowsMatchNotJoinedFault()
    {
        _matchDrawService.Failure = new MatchNotJoinedException();

        Action respondToDraw = () => _matchService.RespondToDraw(SessionToken, MatchId, isAccepted: true);

        Assert.Throws<FaultException<MatchNotJoinedFault>>(respondToDraw);
    }

    [Fact]
    public void RespondToDraw_DrawNotPending_ThrowsDrawNotPendingFault()
    {
        _matchDrawService.Failure = new DrawNotPendingException();

        Action respondToDraw = () => _matchService.RespondToDraw(SessionToken, MatchId, isAccepted: true);

        Assert.Throws<FaultException<DrawNotPendingFault>>(respondToDraw);
    }

    [Fact]
    public void RespondToDraw_MatchRepositoryFailure_ThrowsUntypedFault()
    {
        _matchDrawService.Failure = new MatchRepositoryException();

        Action respondToDraw = () => _matchService.RespondToDraw(SessionToken, MatchId, isAccepted: true);

        Assert.Throws<FaultException>(respondToDraw);
    }

    private static DomainMatch StartClassicMatch()
    {
        var format = new DomainMatchFormat(FakeGameModes.CreateClassic(), ClockMinutes);
        DomainMatchEntrant[] entrants = [new(FirstAccountId, FirstElo), new(SecondAccountId, SecondElo)];
        var match = DomainMatch.StartPrivate(format, entrants, _startedAt);
        FakeMatches.AssignMatchId(match, MatchId);
        return match;
    }

    private static DomainMatch PlayOpening()
    {
        DomainMatch match = StartClassicMatch();
        var destination = new DomainBoardCoordinates(CenterColumnIndex, SecondRowIndex);
        var pawnMove = new DomainPawnMove(FirstAccountId, FirstMoveNumber, destination);
        match.MovePawn(pawnMove, FakeGameModes.ClassicBoardSize, _startedAt.AddSeconds(FirstMoveSecond));
        PlaceWallAt(match, new DomainWallPlacement(SecondAccountId, SecondMoveNumber, CreateVerticalWall(FarColumnIndex)), SecondMoveSecond);
        PlaceWallAt(match, new DomainWallPlacement(FirstAccountId, ThirdMoveNumber, CreateVerticalWall(ClosestColumnIndex)), ThirdMoveSecond);
        match.OfferDraw(FirstAccountId, _startedAt.AddSeconds(DrawOfferSecond));
        match.Disconnect(SecondAccountId, _startedAt.AddSeconds(DisconnectionSecond));
        return match;
    }

    private static DomainWall CreateVerticalWall(int columnIndex)
    {
        var groove = new DomainBoardCoordinates(columnIndex, MiddleRowIndex);
        return new DomainWall(groove, DomainWallOrientation.Vertical);
    }

    private static void PlaceFirstWall(DomainMatch match, DomainWallOrientation orientation)
    {
        var groove = new DomainBoardCoordinates(ClosestColumnIndex, MiddleRowIndex);
        var placement = new DomainWallPlacement(FirstAccountId, FirstMoveNumber, new DomainWall(groove, orientation));
        PlaceWallAt(match, placement, FirstMoveSecond);
    }

    private static void PlaceWallAt(DomainMatch match, DomainWallPlacement placement, int secondsAfterStart)
    {
        match.PlaceWall(placement, FakeGameModes.ClassicBoardSize, _startedAt.AddSeconds(secondsAfterStart));
    }

    private static DomainMatchSnapshot CreateSnapshot(DomainMatch match)
    {
        return new DomainMatchSnapshot
        {
            Match = match,
            BoardSize = FakeGameModes.ClassicBoardSize,
            NicknamesByAccountId = new Dictionary<int, string>
            {
                [FirstAccountId] = FirstNickname,
                [SecondAccountId] = SecondNickname,
            },
            TakenAt = _takenAt,
            RequestingAccountId = FirstAccountId,
        };
    }

    private static PlayerStanding CreateStanding(byte turnOrder, DomainResult? result)
    {
        return new PlayerStanding
        {
            TurnOrder = turnOrder,
            Result = result,
            Placement = FirstPlacement,
            EndReason = DomainEndReason.Goal,
            InitialElo = FirstElo,
            FinalElo = FinalFirstElo,
            RemainingWalls = ThreeWallsLeft,
        };
    }

    private static MatchEndNotice CreateEnding(DomainEndReason endReason)
    {
        PlayerStanding winner = CreateStanding(FirstTurnOrder, DomainResult.Won) with { EndReason = null };
        var loser = new PlayerStanding
        {
            TurnOrder = SecondTurnOrder,
            Result = DomainResult.Lost,
            Placement = SecondPlacement,
            EndReason = DomainEndReason.Abandonment,
            InitialElo = SecondElo,
            FinalElo = FinalSecondElo,
            RemainingWalls = NoWallsLeft,
        };
        return new MatchEndNotice
        {
            EndReason = endReason,
            DecidingTurnOrder = FirstTurnOrder,
            IsRanked = true,
            MoveCount = EndedMoveCount,
            PlayedSeconds = EndedPlayedSeconds,
            Standings = [winner, loser],
        };
    }

    private static ParticipationEndNotice CreateDeparture()
    {
        PlayerStanding departed = CreateStanding(ThirdTurnOrder, DomainResult.Lost) with
        {
            Placement = null,
            EndReason = DomainEndReason.Abandonment,
        };
        return new ParticipationEndNotice
        {
            EndReason = DomainEndReason.Abandonment,
            DepartingTurnOrder = ThirdTurnOrder,
            ActivePlayerCount = ThreeActivePlayers,
            IsRanked = true,
            NextTurnOrder = FourthTurnOrder,
            NextMoveNumber = DepartureNextMoveNumber,
            MoveCount = DepartureMoveCount,
            PlayedSeconds = DeparturePlayedSeconds,
            Standings = [departed],
        };
    }

    private static WallRejectionReason? RecordWallRejectionReason(Action operation)
    {
        Exception? exception = Record.Exception(operation);
        var rejection = exception as FaultException<IllegalWallFault>;
        return rejection?.Detail.Reason;
    }

    private static DrawOfferRejectedFault? RecordDrawRejection(Action operation)
    {
        Exception? exception = Record.Exception(operation);
        var rejection = exception as FaultException<DrawOfferRejectedFault>;
        return rejection?.Detail;
    }

    private static PreviewSummary SummarizePreview(AbandonmentPreview preview)
    {
        return (preview.IsRanked, preview.InitialElo, preview.FinalElo, preview.Placement, preview.ActivePlayerCount);
    }

    private static FormatSummary SummarizeFormat(MatchSnapshot snapshot)
    {
        return (snapshot.MatchId, snapshot.BoardSize, snapshot.WallsPerPlayer, snapshot.ClockMinutes);
    }

    private static PlayerSummary[] SummarizePlayers(MatchSnapshot snapshot)
    {
        SnapshotPlayer[] players = snapshot.Players ?? [];
        return
        [
            .. players
                .Select(player => (player.TurnOrder, player.Nickname, player.EloRating, player.Square, player.RemainingWalls, player.RemainingClockMilliseconds, player.HasEnded, player.IsConnected, player.DisconnectedMilliseconds)),
        ];
    }

    private static MoveSummary[] SummarizeMoves(MatchSnapshot snapshot)
    {
        SnapshotMove[] moves = snapshot.Moves ?? [];
        return
        [
            .. moves
                .Select(playedMove => (playedMove.MoveNumber, playedMove.TurnOrder, playedMove.IsWall, playedMove.Groove, playedMove.Orientation)),
        ];
    }

    private static EndingSummary SummarizeEnding(MatchEndedNotification ending)
    {
        return (ending.MatchId, ending.EndReason, ending.DecidingTurnOrder, ending.IsRanked, ending.MoveCount, ending.PlayedSeconds, ending.OccurredAt);
    }

    private static DepartureSummary SummarizeDeparture(ParticipationEndedNotification departure)
    {
        return (departure.MatchId, departure.EndReason, departure.DepartingTurnOrder, departure.ActivePlayerCount, departure.IsRanked, departure.NextTurnOrder, departure.NextMoveNumber, departure.MoveCount, departure.PlayedSeconds, departure.OccurredAt);
    }

    private static StandingSummary[] SummarizeStandings(MatchStanding[] standings)
    {
        return
        [
            .. standings
                .Select(standing => (standing.TurnOrder, standing.Result, standing.Placement, standing.EndReason, standing.InitialElo, standing.FinalElo, standing.RemainingWalls)),
        ];
    }

    private (int, int) SummarizeGate()
    {
        return (_matchGate.ReceivedMatchId, _matchGate.RunCallCount);
    }

    private (string, int, DateTime, int) SummarizeAbandonmentRequest(int callCount)
    {
        return (_matchAbandonmentService.ReceivedSessionToken, _matchAbandonmentService.ReceivedMatchId, _matchAbandonmentService.ReceivedNow, callCount);
    }

    private (string, ChosenPawnMove, DateTime, int) SummarizePawnRequest()
    {
        return (_matchMoveService.ReceivedSessionToken, _matchMoveService.ReceivedPawnMove, _matchMoveService.ReceivedNow, _matchMoveService.PawnCallCount);
    }

    private (string, ChosenWall, DateTime, int) SummarizeWallRequest()
    {
        return (_matchMoveService.ReceivedSessionToken, _matchMoveService.ReceivedWall, _matchMoveService.ReceivedNow, _matchMoveService.WallCallCount);
    }

    private (string, DateTime, int) SummarizeFindRequest()
    {
        return (_matchConnectionService.ReceivedSessionToken, _matchConnectionService.ReceivedNow, _matchConnectionService.FindCallCount);
    }

    private (string, int, DateTime, int) SummarizeRejoinRequest()
    {
        return (_matchConnectionService.ReceivedSessionToken, _matchConnectionService.ReceivedMatchId, _matchConnectionService.ReceivedNow, _matchConnectionService.RejoinCallCount);
    }

    private (string, int, DateTime, int) SummarizeOfferRequest()
    {
        return (_matchDrawService.ReceivedSessionToken, _matchDrawService.ReceivedMatchId, _matchDrawService.ReceivedNow, _matchDrawService.OfferCallCount);
    }

    private (string, DrawResponse, DateTime, int) SummarizeResponseRequest()
    {
        return (_matchDrawService.ReceivedSessionToken, _matchDrawService.ReceivedResponse, _matchDrawService.ReceivedNow, _matchDrawService.RespondCallCount);
    }
}
