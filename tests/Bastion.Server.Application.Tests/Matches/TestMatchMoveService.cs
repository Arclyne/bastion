using System;
using System.Linq;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Moves;
using Bastion.Domain.Matches.Walls;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Clock;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Matches.Moves;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using Bastion.Server.Application.Tests.GameModes;
using Xunit;

namespace Bastion.Server.Application.Tests.Matches;

public sealed class TestMatchMoveService
{
    private const int MatchId = 21;
    private const int UnknownMatchId = 99;
    private const int FirstAccountId = 12;
    private const int SecondAccountId = 13;
    private const int OutsiderAccountId = 5;
    private const string FirstNickname = "prueba_chat_1";
    private const string SecondNickname = "rival_uno";
    private const string FourthNickname = "cuarta_torre";
    private const string OutsiderNickname = "pedro_peon";
    private const string FirstToken = "first-token";
    private const string SecondToken = "second-token";
    private const string FourthToken = "fourth-token";
    private const string OutsiderToken = "outsider-token";
    private const string UnknownToken = "unknown-token";
    private const short StartingElo = 1000;
    private const byte ClockMinutes = 5;
    private const short SecondMoveNumber = 2;
    private const short ThirdMoveNumber = 3;
    private const string ForwardSquare = "e2";
    private const string StartingSquare = "e1";
    private const string TwoAheadSquare = "e3";
    private const string MalformedSquare = "zz";
    private const string MalformedGroove = "zz";
    private const string SecondPlayerForwardSquare = "e8";
    private const string CenterGroove = "e4";
    private const string FirstRowCenterGroove = "e1";
    private const string LastColumnGroove = "i1";
    private const byte ClassicWallsAfterOne = GameModeSampleFactory.ClassicWallsPerPlayer - 1;
    private const byte SingleWallPerPlayer = 1;
    private const string QuickFirstPlayerGoalSquare = "d7";
    private const int TwoStartedStatistics = 2;
    private const int BothPlayers = 2;

    private static readonly DateTime _startedAt = new(2026, 11, 12, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _now = new(2026, 11, 12, 18, 0, 20, DateTimeKind.Utc);
    private static readonly DateTime _afterClockRanOut = new(2026, 11, 12, 18, 6, 0, DateTimeKind.Utc);
    private static readonly ConnectedPlayer _firstPlayer = new(FirstAccountId, FirstNickname);
    private static readonly ConnectedPlayer _secondPlayer = new(SecondAccountId, SecondNickname);
    private static readonly ConnectedPlayer _outsider = new(OutsiderAccountId, OutsiderNickname);
    private static readonly ConnectedPlayer _secondOfFour = new(
        BlockedPawnMatchFactory.SecondAccountId,
        SecondNickname);

    private static readonly ConnectedPlayer _fourthPlayer = new(
        BlockedPawnMatchFactory.FourthAccountId,
        FourthNickname);

    private static readonly DateTime _clockOfFourRanOutAt = new(2026, 11, 20, 18, 6, 0, DateTimeKind.Utc);
    private static readonly MatchEntrant _firstEntrant = new(FirstAccountId, StartingElo);
    private static readonly MatchEntrant _secondEntrant = new(SecondAccountId, StartingElo);
    private static readonly MatchEntrant[] _entrants = [_firstEntrant, _secondEntrant];

    private static readonly string[] _quickMovesBeforeFirstPlayerGoal =
    [
        "d2", "c7", "d3", "c6", "d4", "c5", "d5", "c4", "d6", "c3",
    ];

    private readonly FakeSessionVerifier _sessionVerifier = new();
    private readonly FakeMatchRepository _matchRepository = new();
    private readonly FakeMatchMoveNotifier _matchMoveNotifier = new();
    private readonly FakeMatchEndNotifier _matchEndNotifier = new();
    private readonly MatchClosureStore _closureStore = new();
    private readonly MatchReviewLog _reviewLog = new();
    private readonly FakeMatchDrawNotifier _drawNotifier = new();
    private readonly MatchMoveService _matchMoveService;

    public TestMatchMoveService()
    {
        var matchCloser = new MatchCloser(_matchRepository, _matchEndNotifier, _closureStore, _reviewLog);
        _matchMoveService = new MatchMoveService(
            _sessionVerifier, _matchRepository, _matchMoveNotifier, matchCloser, _drawNotifier);
    }

    [Fact]
    public void MovePawn_ValidMove_SavesMatchWithMove()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, ForwardSquare);

        _matchMoveService.MovePawn(FirstToken, chosenMove, _now);

        Match savedMatch = _matchRepository.MatchesSavedWithMove.Single();
        Assert.Single(savedMatch.Moves);
    }

    [Fact]
    public void MovePawn_ValidMove_NotifiesBothPlayers()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, ForwardSquare);
        int[] expectedRecipients = [FirstAccountId, SecondAccountId];

        _matchMoveService.MovePawn(FirstToken, chosenMove, _now);

        NotifiedPawnMove notified = _matchMoveNotifier.NotifiedPawnMoves.Single();
        Assert.Equal(expectedRecipients, notified.RecipientAccountIds);
    }

    [Fact]
    public void MovePawn_ValidMove_NotifiesSquareThePawnLeft()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, ForwardSquare);

        _matchMoveService.MovePawn(FirstToken, chosenMove, _now);

        NotifiedPawnMove notified = _matchMoveNotifier.NotifiedPawnMoves.Single();
        Assert.Equal(StartingSquare, notified.Notice.FromSquare);
    }

    [Fact]
    public void MovePawn_ValidMove_NotifiesSecondPlayerTurn()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, ForwardSquare);

        _matchMoveService.MovePawn(FirstToken, chosenMove, _now);

        NotifiedPawnMove notified = _matchMoveNotifier.NotifiedPawnMoves.Single();
        Assert.Equal(Match.SecondTurnOrder, notified.Notice.NextTurnOrder);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public void MovePawn_EnglishOrSpanishNickname_NotifiesSameNickname(string nickname)
    {
        var mover = new ConnectedPlayer(FirstAccountId, nickname);
        _sessionVerifier.Add(FirstToken, mover);
        AddClassicMatch();
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, ForwardSquare);

        _matchMoveService.MovePawn(FirstToken, chosenMove, _now);

        NotifiedPawnMove notified = _matchMoveNotifier.NotifiedPawnMoves.Single();
        Assert.Equal(nickname, notified.Notice.MoverNickname);
    }

    [Fact]
    public void MovePawn_RivalHasTurn_ThrowsNotYourTurnException()
    {
        _sessionVerifier.Add(SecondToken, _secondPlayer);
        AddClassicMatch();
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, SecondPlayerForwardSquare);

        Action movePawn = () => _matchMoveService.MovePawn(SecondToken, chosenMove, _now);

        Assert.Throws<NotYourTurnException>(movePawn);
    }

    [Fact]
    public void MovePawn_MoveNumberAhead_ThrowsNotYourTurnException()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenPawnMove chosenMove = CreateMove(SecondMoveNumber, ForwardSquare);

        Action movePawn = () => _matchMoveService.MovePawn(FirstToken, chosenMove, _now);

        Assert.Throws<NotYourTurnException>(movePawn);
    }

    [Fact]
    public void MovePawn_MoveNumberAhead_ReportsExpectedMoveNumber()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenPawnMove chosenMove = CreateMove(SecondMoveNumber, ForwardSquare);
        Action movePawn = () => _matchMoveService.MovePawn(FirstToken, chosenMove, _now);

        Exception? exception = Record.Exception(movePawn);

        var rejection = exception as NotYourTurnException;
        Assert.Equal(Match.FirstMoveNumber, rejection?.NextMoveNumber);
    }

    [Fact]
    public void MovePawn_UnreachableSquare_ThrowsIllegalMoveException()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, TwoAheadSquare);

        Action movePawn = () => _matchMoveService.MovePawn(FirstToken, chosenMove, _now);

        Assert.Throws<IllegalMoveException>(movePawn);
    }

    [Fact]
    public void MovePawn_MalformedSquare_ThrowsIllegalMoveException()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, MalformedSquare);

        Action movePawn = () => _matchMoveService.MovePawn(FirstToken, chosenMove, _now);

        Assert.Throws<IllegalMoveException>(movePawn);
    }

    [Fact]
    public void MovePawn_UnreachableSquare_SavesNothing()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, TwoAheadSquare);
        Action movePawn = () => _matchMoveService.MovePawn(FirstToken, chosenMove, _now);

        _ = Record.Exception(movePawn);

        Assert.Empty(_matchRepository.MatchesSavedWithMove);
    }

    [Fact]
    public void MovePawn_Outsider_ThrowsMatchNotJoinedException()
    {
        _sessionVerifier.Add(OutsiderToken, _outsider);
        AddClassicMatch();
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, ForwardSquare);

        Action movePawn = () => _matchMoveService.MovePawn(OutsiderToken, chosenMove, _now);

        Assert.Throws<MatchNotJoinedException>(movePawn);
    }

    [Fact]
    public void MovePawn_UnknownMatch_ThrowsMatchNotJoinedException()
    {
        _sessionVerifier.Add(FirstToken, _firstPlayer);
        var chosenMove = new ChosenPawnMove(UnknownMatchId, Match.FirstMoveNumber, ForwardSquare);

        Action movePawn = () => _matchMoveService.MovePawn(FirstToken, chosenMove, _now);

        Assert.Throws<MatchNotJoinedException>(movePawn);
    }

    [Fact]
    public void MovePawn_UnknownSession_ThrowsInvalidSessionException()
    {
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, ForwardSquare);

        Action movePawn = () => _matchMoveService.MovePawn(UnknownToken, chosenMove, _now);

        Assert.Throws<InvalidSessionException>(movePawn);
    }

    [Fact]
    public void PlaceWall_FreeGroove_SavesMatchWithWallMove()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenWall wall = CreateWall(Match.FirstMoveNumber, CenterGroove);

        _matchMoveService.PlaceWall(FirstToken, wall, _now);

        Match savedMatch = _matchRepository.MatchesSavedWithMove.Single();
        Move savedMove = savedMatch.Moves.Single();
        Assert.Equal(MoveType.Wall, savedMove.MoveType);
    }

    [Fact]
    public void PlaceWall_FreeGroove_NotifiesBothPlayers()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenWall wall = CreateWall(Match.FirstMoveNumber, CenterGroove);
        int[] expectedRecipients = [FirstAccountId, SecondAccountId];

        _matchMoveService.PlaceWall(FirstToken, wall, _now);

        NotifiedWallPlacement notified = _matchMoveNotifier.NotifiedWallPlacements.Single();
        Assert.Equal(expectedRecipients, notified.RecipientAccountIds);
    }

    [Fact]
    public void PlaceWall_FreeGroove_NotifiesWallsLeft()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenWall wall = CreateWall(Match.FirstMoveNumber, CenterGroove);

        _matchMoveService.PlaceWall(FirstToken, wall, _now);

        NotifiedWallPlacement notified = _matchMoveNotifier.NotifiedWallPlacements.Single();
        Assert.Equal(ClassicWallsAfterOne, notified.Notice.RemainingWalls);
    }

    [Fact]
    public void PlaceWall_FreeGroove_NotifiesSecondPlayerTurn()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenWall wall = CreateWall(Match.FirstMoveNumber, CenterGroove);

        _matchMoveService.PlaceWall(FirstToken, wall, _now);

        NotifiedWallPlacement notified = _matchMoveNotifier.NotifiedWallPlacements.Single();
        Assert.Equal(Match.SecondTurnOrder, notified.Notice.NextTurnOrder);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public void PlaceWall_EnglishOrSpanishNickname_NotifiesSameNickname(string nickname)
    {
        var placer = new ConnectedPlayer(FirstAccountId, nickname);
        _sessionVerifier.Add(FirstToken, placer);
        AddClassicMatch();
        ChosenWall wall = CreateWall(Match.FirstMoveNumber, CenterGroove);

        _matchMoveService.PlaceWall(FirstToken, wall, _now);

        NotifiedWallPlacement notified = _matchMoveNotifier.NotifiedWallPlacements.Single();
        Assert.Equal(nickname, notified.Notice.PlacerNickname);
    }

    [Fact]
    public void PlaceWall_RivalHasTurn_ThrowsNotYourTurnException()
    {
        _sessionVerifier.Add(SecondToken, _secondPlayer);
        AddClassicMatch();
        ChosenWall wall = CreateWall(Match.FirstMoveNumber, CenterGroove);

        Action placeWall = () => _matchMoveService.PlaceWall(SecondToken, wall, _now);

        Assert.Throws<NotYourTurnException>(placeWall);
    }

    [Fact]
    public void PlaceWall_GrooveTaken_RejectsGrooveTaken()
    {
        _sessionVerifier.Add(FirstToken, _firstPlayer);
        _sessionVerifier.Add(SecondToken, _secondPlayer);
        AddClassicMatch();
        PlaceFirstPlayerCenterWall();
        ChosenWall wall = CreateWall(SecondMoveNumber, CenterGroove);
        Action placeWall = () => _matchMoveService.PlaceWall(SecondToken, wall, _now);

        Exception? exception = Record.Exception(placeWall);

        var rejection = exception as IllegalWallException;
        Assert.Equal(WallRejectionReason.GrooveTaken, rejection?.Reason);
    }

    [Fact]
    public void PlaceWall_GrooveOnLastColumn_RejectsOutOfBoard()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenWall wall = CreateWall(Match.FirstMoveNumber, LastColumnGroove);
        Action placeWall = () => _matchMoveService.PlaceWall(FirstToken, wall, _now);

        Exception? exception = Record.Exception(placeWall);

        var rejection = exception as IllegalWallException;
        Assert.Equal(WallRejectionReason.OutOfBoard, rejection?.Reason);
    }

    [Fact]
    public void PlaceWall_MalformedGroove_RejectsOutOfBoard()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenWall wall = CreateWall(Match.FirstMoveNumber, MalformedGroove);
        Action placeWall = () => _matchMoveService.PlaceWall(FirstToken, wall, _now);

        Exception? exception = Record.Exception(placeWall);

        var rejection = exception as IllegalWallException;
        Assert.Equal(WallRejectionReason.OutOfBoard, rejection?.Reason);
    }

    [Fact]
    public void PlaceWall_NoWallsLeft_RejectsNoWallsLeft()
    {
        _sessionVerifier.Add(FirstToken, _firstPlayer);
        _sessionVerifier.Add(SecondToken, _secondPlayer);
        MatchFormat classicFormat = CreateClassicFormat();
        MatchFormat singleWallFormat = classicFormat with { WallsPerPlayer = SingleWallPerPlayer };
        AddMatch(singleWallFormat);
        PlaceFirstPlayerCenterWall();
        ChosenPawnMove secondMove = CreateMove(SecondMoveNumber, SecondPlayerForwardSquare);
        _matchMoveService.MovePawn(SecondToken, secondMove, _now);
        ChosenWall wall = CreateWall(ThirdMoveNumber, FirstRowCenterGroove);
        Action placeWall = () => _matchMoveService.PlaceWall(FirstToken, wall, _now);

        Exception? exception = Record.Exception(placeWall);

        var rejection = exception as IllegalWallException;
        Assert.Equal(WallRejectionReason.NoWallsLeft, rejection?.Reason);
    }

    [Fact]
    public void PlaceWall_GrooveTaken_SavesOnlyFirstWall()
    {
        _sessionVerifier.Add(FirstToken, _firstPlayer);
        _sessionVerifier.Add(SecondToken, _secondPlayer);
        AddClassicMatch();
        PlaceFirstPlayerCenterWall();
        ChosenWall wall = CreateWall(SecondMoveNumber, CenterGroove);
        Action placeWall = () => _matchMoveService.PlaceWall(SecondToken, wall, _now);

        _ = Record.Exception(placeWall);

        Assert.Single(_matchRepository.MatchesSavedWithMove);
    }

    [Fact]
    public void MovePawn_ValidMove_AnnouncesNoEnd()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, ForwardSquare);

        _matchMoveService.MovePawn(FirstToken, chosenMove, _now);

        Assert.Empty(_matchEndNotifier.NotifiedMatchEnds);
    }

    [Fact]
    public void MovePawn_PawnReachesGoal_SavesClosureWithTheMove()
    {
        PlayQuickMatchBeforeFirstPlayerGoal();

        MoveFirstPlayerToGoal();

        Assert.Single(_matchRepository.ClosuresSavedWithMove);
    }

    [Fact]
    public void MovePawn_PawnReachesGoal_SavesNoPlainMove()
    {
        PlayQuickMatchBeforeFirstPlayerGoal();
        int savedMoveCount = _matchRepository.MatchesSavedWithMove.Count;

        MoveFirstPlayerToGoal();

        Assert.Equal(savedMoveCount, _matchRepository.MatchesSavedWithMove.Count);
    }

    [Fact]
    public void MovePawn_PawnReachesGoal_StartsStatisticsOfBothPlayers()
    {
        PlayQuickMatchBeforeFirstPlayerGoal();

        MoveFirstPlayerToGoal();

        MatchClosure savedClosure = _matchRepository.ClosuresSavedWithMove.Single();
        Assert.Equal(TwoStartedStatistics, savedClosure.StartedStatistics.Count);
    }

    [Fact]
    public void MovePawn_PawnReachesGoal_AnnouncesGoalAsEndReason()
    {
        PlayQuickMatchBeforeFirstPlayerGoal();

        MoveFirstPlayerToGoal();

        NotifiedMatchEnd notified = _matchEndNotifier.NotifiedMatchEnds.Single();
        Assert.Equal(MatchEndReason.Goal, notified.Notice.EndReason);
    }

    [Fact]
    public void MovePawn_PawnReachesGoal_AnnouncesEndToBothPlayers()
    {
        PlayQuickMatchBeforeFirstPlayerGoal();
        int[] expectedRecipients = [FirstAccountId, SecondAccountId];

        MoveFirstPlayerToGoal();

        NotifiedMatchEnd notified = _matchEndNotifier.NotifiedMatchEnds.Single();
        Assert.Equal(expectedRecipients, notified.RecipientAccountIds);
    }

    [Fact]
    public void MovePawn_PawnReachesGoal_AnnouncesNoDeparture()
    {
        PlayQuickMatchBeforeFirstPlayerGoal();

        MoveFirstPlayerToGoal();

        Assert.Empty(_matchEndNotifier.NotifiedParticipationEnds);
    }

    [Fact]
    public void MovePawn_GoalWithRivalsStillPlaying_AnnouncesTheDeparture()
    {
        Match match = BlockedPawnMatchFactory.CreateBeforeReachingTheGoal();
        AddFourPlayerMatch(match);
        short goalMoveNumber = match.GetNextMoveNumber();
        ChosenPawnMove goalMove = CreateMove(goalMoveNumber, BlockedPawnMatchFactory.LastStepToTheGoal);

        _matchMoveService.MovePawn(FourthToken, goalMove, BlockedPawnMatchFactory.PlayedAt);

        NotifiedParticipationEnd notified = _matchEndNotifier.NotifiedParticipationEnds.Single();
        Assert.Equal(Match.FourthTurnOrder, notified.Notice.DepartingTurnOrder);
    }

    [Fact]
    public void MovePawn_GoalWithRivalsStillPlaying_KeepsTheMatchOpen()
    {
        Match match = BlockedPawnMatchFactory.CreateBeforeReachingTheGoal();
        AddFourPlayerMatch(match);
        short goalMoveNumber = match.GetNextMoveNumber();
        ChosenPawnMove goalMove = CreateMove(goalMoveNumber, BlockedPawnMatchFactory.LastStepToTheGoal);

        _matchMoveService.MovePawn(FourthToken, goalMove, BlockedPawnMatchFactory.PlayedAt);

        Assert.Empty(_matchEndNotifier.NotifiedMatchEnds);
    }

    [Fact]
    public void MovePawn_ClockOfAnotherPlayerRanOut_SavesTheMove()
    {
        Match match = BlockedPawnMatchFactory.CreateBeforeTheFirstPlay();
        AddFourPlayerMatch(match);
        _sessionVerifier.Add(SecondToken, _secondOfFour);
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, SecondPlayerForwardSquare);

        _matchMoveService.MovePawn(SecondToken, chosenMove, _clockOfFourRanOutAt);

        Assert.Single(match.Moves);
    }

    [Fact]
    public void MovePawn_ClockRanOut_ThrowsMatchNotJoinedException()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, ForwardSquare);

        Action movePawn = () => _matchMoveService.MovePawn(FirstToken, chosenMove, _afterClockRanOut);

        Assert.Throws<MatchNotJoinedException>(movePawn);
    }

    [Fact]
    public void MovePawn_ClockRanOut_SavesClosureWithoutTheMove()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, ForwardSquare);

        Action movePawn = () => _matchMoveService.MovePawn(FirstToken, chosenMove, _afterClockRanOut);
        _ = Record.Exception(movePawn);

        MatchClosure closure = _matchRepository.ClosuresSavedWithoutMove.Single();
        Assert.Empty(closure.Match.Moves);
    }

    [Fact]
    public void MovePawn_ClockRanOut_AnnouncesTimeoutAsEndReason()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, ForwardSquare);

        Action movePawn = () => _matchMoveService.MovePawn(FirstToken, chosenMove, _afterClockRanOut);
        _ = Record.Exception(movePawn);

        NotifiedMatchEnd notified = _matchEndNotifier.NotifiedMatchEnds.Single();
        Assert.Equal(MatchEndReason.Timeout, notified.Notice.EndReason);
    }

    [Fact]
    public void PlaceWall_ClockRanOut_ThrowsMatchNotJoinedException()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenWall centerWall = CreateWall(Match.FirstMoveNumber, CenterGroove);

        Action placeWall = () => _matchMoveService.PlaceWall(FirstToken, centerWall, _afterClockRanOut);

        Assert.Throws<MatchNotJoinedException>(placeWall);
    }

    [Fact]
    public void MovePawn_RivalOfferedDraw_TellsBothTheOfferExpired()
    {
        _sessionVerifier.Add(SecondToken, _secondPlayer);
        AddFirstPlayerWithClassicMatch();
        Match match = _matchRepository.MatchesById[MatchId];
        match.OfferDraw(SecondAccountId, _now);
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, ForwardSquare);

        _matchMoveService.MovePawn(FirstToken, chosenMove, _now);

        Assert.Equal(BothPlayers, _drawNotifier.ExpiryRecipients.Count);
    }

    [Fact]
    public void PlaceWall_RivalOfferedDraw_TellsBothTheOfferExpired()
    {
        _sessionVerifier.Add(SecondToken, _secondPlayer);
        AddFirstPlayerWithClassicMatch();
        Match match = _matchRepository.MatchesById[MatchId];
        match.OfferDraw(SecondAccountId, _now);
        ChosenWall wall = CreateWall(Match.FirstMoveNumber, CenterGroove);

        _matchMoveService.PlaceWall(FirstToken, wall, _now);

        Assert.Equal(BothPlayers, _drawNotifier.ExpiryRecipients.Count);
    }

    [Fact]
    public void MovePawn_NoDrawOffer_NotifiesNoExpiry()
    {
        AddFirstPlayerWithClassicMatch();
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, ForwardSquare);

        _matchMoveService.MovePawn(FirstToken, chosenMove, _now);

        Assert.Empty(_drawNotifier.ExpiryRecipients);
    }

    [Fact]
    public void MovePawn_ClockRanOutDuringAPause_MovesThePawn()
    {
        AddFirstPlayerWithClassicMatch();
        DateTime pausedAt = _startedAt.AddSeconds(MatchClockPolicy.OpeningDelaySeconds);
        _reviewLog.RecordReview(pausedAt);
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, ForwardSquare);

        _matchMoveService.MovePawn(FirstToken, chosenMove, pausedAt.AddMinutes(ClockMinutes));

        Assert.Single(_matchMoveNotifier.NotifiedPawnMoves);
    }

    [Fact]
    public void MovePawn_RivalAwayTheWholeDelay_EndsByDisconnection()
    {
        AddFirstPlayerWithClassicMatch();
        Match match = _matchRepository.MatchesById[MatchId];
        match.Disconnect(SecondAccountId, _now - MatchConnectionPolicy.ReturnDelay);

        _ = Record.Exception(MoveFirstPlayerForward);

        NotifiedMatchEnd notified = _matchEndNotifier.NotifiedMatchEnds.Single();
        Assert.Equal(MatchEndReason.Disconnection, notified.Notice.EndReason);
    }

    [Fact]
    public void MovePawn_SavedButUnconfirmed_NotifiesTheMove()
    {
        AddFirstPlayerWithClassicMatch();
        _matchRepository.MoveSaveFailure = new MatchRepositoryException();
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, ForwardSquare);

        _matchMoveService.MovePawn(FirstToken, chosenMove, _now);

        NotifiedPawnMove notified = _matchMoveNotifier.NotifiedPawnMoves.Single();
        Assert.Equal(ForwardSquare, notified.Notice.ToSquare);
    }

    [Fact]
    public void MovePawn_UnconfirmedMoveSkipsAPlayer_NotifiesTheFollowingTurn()
    {
        Match match = BlockedPawnMatchFactory.CreateBeforeLastPawnMove(BlockedPawnMatchFactory.SingleWall);
        AddFourPlayerMatch(match);
        _matchRepository.MoveSaveFailure = new MatchRepositoryException();
        short lastMoveNumber = match.GetNextMoveNumber();
        ChosenPawnMove lastMove = CreateMove(lastMoveNumber, BlockedPawnMatchFactory.LastPawnMove);

        _matchMoveService.MovePawn(FourthToken, lastMove, BlockedPawnMatchFactory.PlayedAt);

        NotifiedPawnMove notified = _matchMoveNotifier.NotifiedPawnMoves.Single();
        Assert.Equal(Match.SecondTurnOrder, notified.Notice.NextTurnOrder);
    }

    [Fact]
    public void PlaceWall_SavedButUnconfirmed_NotifiesTheWall()
    {
        AddFirstPlayerWithClassicMatch();
        _matchRepository.MoveSaveFailure = new MatchRepositoryException();

        PlaceFirstPlayerCenterWall();

        NotifiedWallPlacement notified = _matchMoveNotifier.NotifiedWallPlacements.Single();
        Assert.Equal(CenterGroove, notified.Notice.Groove);
    }

    [Fact]
    public void MovePawn_NeverSaved_ThrowsTheFailure()
    {
        AddFirstPlayerWithClassicMatch();
        _matchRepository.MoveSaveFailure = new MatchRepositoryException();
        _matchRepository.SaveFailing = AddClassicMatch;

        Exception? failure = Record.Exception(MoveFirstPlayerForward);

        Assert.Same(_matchRepository.MoveSaveFailure, failure);
    }

    [Fact]
    public void MovePawn_NeverSaved_NotifiesNobody()
    {
        AddFirstPlayerWithClassicMatch();
        _matchRepository.MoveSaveFailure = new MatchRepositoryException();
        _matchRepository.SaveFailing = AddClassicMatch;

        Record.Exception(MoveFirstPlayerForward);

        Assert.Empty(_matchMoveNotifier.NotifiedPawnMoves);
    }

    [Fact]
    public void MovePawn_OnlyAnEarlierMoveSaved_ThrowsTheFailure()
    {
        AddFirstPlayerWithClassicMatch();
        PlayFirstTwoMoves();
        _matchRepository.MoveSaveFailure = new MatchRepositoryException();
        _matchRepository.SaveFailing = AddMatchWithFirstTwoMoves;
        ChosenPawnMove thirdMove = CreateMove(ThirdMoveNumber, TwoAheadSquare);

        Action movePawn = () => _matchMoveService.MovePawn(FirstToken, thirdMove, _now);

        Assert.Throws<MatchRepositoryException>(movePawn);
    }

    [Fact]
    public void MovePawn_DatabaseStillDown_ThrowsTheFailure()
    {
        AddFirstPlayerWithClassicMatch();
        _matchRepository.MoveSaveFailure = new MatchRepositoryException();
        _matchRepository.SaveFailing = BreakReadings;

        Action movePawn = MoveFirstPlayerForward;

        Assert.Throws<MatchRepositoryException>(movePawn);
    }

    private void MoveFirstPlayerForward()
    {
        ChosenPawnMove chosenMove = CreateMove(Match.FirstMoveNumber, ForwardSquare);
        _matchMoveService.MovePawn(FirstToken, chosenMove, _now);
    }

    private void PlayFirstTwoMoves()
    {
        _sessionVerifier.Add(SecondToken, _secondPlayer);
        MoveFirstPlayerForward();
        ChosenPawnMove secondMove = CreateMove(SecondMoveNumber, SecondPlayerForwardSquare);
        _matchMoveService.MovePawn(SecondToken, secondMove, _now);
    }

    private void AddMatchWithFirstTwoMoves()
    {
        _matchRepository.MoveSaveFailure = null;
        AddClassicMatch();
        PlayFirstTwoMoves();
        _matchRepository.MoveSaveFailure = new MatchRepositoryException();
    }

    private void BreakReadings()
    {
        _matchRepository.MatchReadFailure = new MatchRepositoryException();
    }

    private void PlayQuickMatchBeforeFirstPlayerGoal()
    {
        _sessionVerifier.Add(FirstToken, _firstPlayer);
        _sessionVerifier.Add(SecondToken, _secondPlayer);
        GameMode quickMode = GameModeSampleFactory.CreateQuick();
        _matchRepository.ActiveGameMode = quickMode;
        var quickFormat = new MatchFormat(quickMode, ClockMinutes);
        AddMatch(quickFormat);
        string[] tokensInTurnOrder = [FirstToken, SecondToken];
        for (int moveIndex = 0; moveIndex < _quickMovesBeforeFirstPlayerGoal.Length; moveIndex++)
        {
            string token = tokensInTurnOrder[moveIndex % tokensInTurnOrder.Length];
            int moveNumber = moveIndex + Match.FirstMoveNumber;
            short expectedMoveNumber = (short)moveNumber;
            ChosenPawnMove chosenMove = CreateMove(expectedMoveNumber, _quickMovesBeforeFirstPlayerGoal[moveIndex]);
            _matchMoveService.MovePawn(token, chosenMove, _now);
        }
    }

    private void MoveFirstPlayerToGoal()
    {
        int moveNumber = _quickMovesBeforeFirstPlayerGoal.Length + Match.FirstMoveNumber;
        short goalMoveNumber = (short)moveNumber;
        ChosenPawnMove goalMove = CreateMove(goalMoveNumber, QuickFirstPlayerGoalSquare);
        _matchMoveService.MovePawn(FirstToken, goalMove, _now);
    }

    private void AddFourPlayerMatch(Match match)
    {
        _sessionVerifier.Add(FourthToken, _fourthPlayer);
        _matchRepository.ActiveGameMode = GameModeSampleFactory.CreateFourPlayers();
        _matchRepository.MatchesById[MatchId] = match;
        _matchRepository.MatchesById[match.MatchId] = match;
    }

    private void AddFirstPlayerWithClassicMatch()
    {
        _sessionVerifier.Add(FirstToken, _firstPlayer);
        AddClassicMatch();
    }

    private void AddClassicMatch()
    {
        MatchFormat classicFormat = CreateClassicFormat();
        AddMatch(classicFormat);
    }

    private static MatchFormat CreateClassicFormat()
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        return new MatchFormat(classicMode, ClockMinutes);
    }

    private void AddMatch(MatchFormat format)
    {
        var match = Match.StartRanked(format, _entrants, _startedAt);
        _matchRepository.MatchesById[MatchId] = match;
        _matchRepository.MatchesById[match.MatchId] = match;
    }

    private static ChosenPawnMove CreateMove(short moveNumber, string destinationSquare)
    {
        return new ChosenPawnMove(MatchId, moveNumber, destinationSquare);
    }

    private void PlaceFirstPlayerCenterWall()
    {
        ChosenWall centerWall = CreateWall(Match.FirstMoveNumber, CenterGroove);
        _matchMoveService.PlaceWall(FirstToken, centerWall, _now);
    }

    private static ChosenWall CreateWall(short moveNumber, string groove)
    {
        return new ChosenWall
        {
            MatchId = MatchId,
            MoveNumber = moveNumber,
            Groove = groove,
            Orientation = WallOrientation.Horizontal,
        };
    }
}
