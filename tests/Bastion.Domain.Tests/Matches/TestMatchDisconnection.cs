using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Matches.Moves;
using Bastion.Domain.Matches.Walls;
using Bastion.Domain.Tests.GameModes;
using Xunit;

namespace Bastion.Domain.Tests.Matches;

public sealed class TestMatchDisconnection
{
    private const int FirstAccountId = 3;
    private const int SecondAccountId = 6;
    private const int ThirdAccountId = 7;
    private const int FourthAccountId = 8;
    private const short StartingElo = 1000;
    private const short EvenFourPlayerElo = 1500;
    private const short StrongFourPlayerElo = 1600;
    private const short WeakFourPlayerElo = 1400;
    private const short FirstPlaceWithoutDisconnectedElo = 1514;
    private const short LeaverWithoutDisconnectedElo = 1482;
    private const byte ClockMinutes = 5;
    private const byte FirstPlacement = 1;
    private const byte LastOfFourPlacement = 4;
    private const int OneMillisecondEarly = -1;
    private const int RightOnTime = 0;
    private const char MoveSeparator = ' ';
    private const string FirstOneStepAhead = "e2";
    private const string FirstTwoStepsAhead = "e2 d9 e3";
    private const string SecondOneStepAhead = "d1 e8";
    private const string BothOneStepAhead = "e2 e8";
    private const string QuickFirstOneStepAheadAfterBothMoved = "d2 d6 d3";
    private const string CenterGrooveSquare = "e4";

    private static readonly DateTime _startedAt = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _movedAt = new(2026, 12, 9, 18, 0, 30, DateTimeKind.Utc);
    private static readonly DateTime _abandonedAt = new(2026, 12, 9, 18, 0, 45, DateTimeKind.Utc);
    private static readonly DateTime _disconnectedAt = new(2026, 12, 9, 18, 1, 0, DateTimeKind.Utc);
    private static readonly DateTime _laterDisconnectedAt = new(2026, 12, 9, 18, 1, 10, DateTimeKind.Utc);
    private static readonly DateTime _checkedLateAt = new(2026, 12, 9, 18, 5, 0, DateTimeKind.Utc);
    private static readonly DateTime _halfMinuteAway = _disconnectedAt.AddSeconds(30);
    private static readonly DateTime _fullDelayAway = _disconnectedAt + MatchConnectionPolicy.ReturnDelay;
    private static readonly DateTime _bothFullDelayAway = _laterDisconnectedAt + MatchConnectionPolicy.ReturnDelay;
    private static readonly int[] _twoPlayerAccountIds = [FirstAccountId, SecondAccountId];
    private static readonly ParticipationResult?[] _bothDrawn = [ParticipationResult.Draw, ParticipationResult.Draw];
    private static readonly short?[] _noFinalElos = [null, null];
    private static readonly bool[] _onlySecondDisconnected = [false, true];

    [Theory]
    [InlineData(OneMillisecondEarly, false)]
    [InlineData(RightOnTime, true)]
    public void HasAbsenceToResolve_TimeAwayAtTheReturnDelay_ReturnsWhetherTheDelayRanOut(
        int millisecondsPastDelay,
        bool expectedHasAbsence)
    {
        Match match = StartRankedTwoPlayerMatch();
        match.Disconnect(SecondAccountId, _disconnectedAt);
        DateTime checkedAt = _fullDelayAway.AddMilliseconds(millisecondsPastDelay);

        bool hasAbsence = match.HasAbsenceToResolve(checkedAt);

        Assert.Equal(expectedHasAbsence, hasAbsence);
    }

    [Fact]
    public void ReturnAfterEnd_EndedWhileAway_MarksThePlayerConnected()
    {
        Match match = StartRankedTwoPlayerMatch();
        match.Disconnect(SecondAccountId, _disconnectedAt);
        match.Abandon(FirstAccountId, _halfMinuteAway);

        match.ReturnAfterEnd(SecondAccountId);

        Assert.True(match.GetParticipation(SecondAccountId).IsConnected);
    }

    [Fact]
    public void ReturnAfterEnd_MatchInProgress_ThrowsInvalidOperationException()
    {
        Match match = StartRankedTwoPlayerMatch();
        Action returnAfterEnd = () => match.ReturnAfterEnd(SecondAccountId);

        Assert.Throws<InvalidOperationException>(returnAfterEnd);
    }

    [Fact]
    public void HasAbsenceToResolve_CameBack_ReturnsFalse()
    {
        Match match = StartRankedTwoPlayerMatch();
        match.Disconnect(SecondAccountId, _disconnectedAt);
        match.Reconnect(SecondAccountId);

        bool hasAbsence = match.HasAbsenceToResolve(_fullDelayAway);

        Assert.False(hasAbsence);
    }

    [Fact]
    public void HasAbsenceToResolve_DisconnectedAgainAfterComingBack_CountsFromTheLastDisconnection()
    {
        Match match = StartRankedTwoPlayerMatch();
        match.Disconnect(SecondAccountId, _disconnectedAt);
        match.Reconnect(SecondAccountId);
        match.Disconnect(SecondAccountId, _laterDisconnectedAt);

        bool hasAbsence = match.HasAbsenceToResolve(_fullDelayAway);

        Assert.False(hasAbsence);
    }

    [Fact]
    public void HasAbsenceToResolve_BothOfTwoPlayersAway_ReturnsTrue()
    {
        Match match = StartRankedTwoPlayerMatch();
        match.Disconnect(FirstAccountId, _disconnectedAt);
        match.Disconnect(SecondAccountId, _laterDisconnectedAt);

        bool hasAbsence = match.HasAbsenceToResolve(_bothFullDelayAway);

        Assert.True(hasAbsence);
    }

    [Fact]
    public void HasAbsenceToResolve_EveryOneOfFourPlayersAway_ReturnsFalse()
    {
        Match match = StartRankedFourPlayerMatch();
        int[] accountIds = [FirstAccountId, SecondAccountId, ThirdAccountId, FourthAccountId];
        foreach (int accountId in accountIds)
        {
            match.Disconnect(accountId, _disconnectedAt);
        }

        bool hasAbsence = match.HasAbsenceToResolve(_fullDelayAway);

        Assert.False(hasAbsence);
    }

    [Fact]
    public void ResolveAbsence_TwoPlayersWithoutMoves_EndsInDraw()
    {
        Match match = StartRankedTwoPlayerMatch();
        match.Disconnect(SecondAccountId, _disconnectedAt);

        match.ResolveAbsence(_fullDelayAway, GameModeSampleFactory.ClassicBoardSize);

        IEnumerable<ParticipationResult?> results = ListResults(match);
        Assert.Equal(_bothDrawn, results);
    }

    [Theory]
    [InlineData(FirstOneStepAhead)]
    [InlineData(BothOneStepAhead)]
    public void ResolveAbsence_TwoPlayersAfterMoves_EndsByDisconnection(string squares)
    {
        Match match = StartRankedTwoPlayerMatch();
        PlaySquares(match, squares, GameModeSampleFactory.ClassicBoardSize);
        match.Disconnect(SecondAccountId, _disconnectedAt);

        match.ResolveAbsence(_fullDelayAway, GameModeSampleFactory.ClassicBoardSize);

        Assert.Equal(MatchEndReason.Disconnection, match.EndReason);
    }

    [Theory]
    [InlineData(FirstOneStepAhead, SecondAccountId, FirstAccountId)]
    [InlineData(FirstOneStepAhead, FirstAccountId, FirstAccountId)]
    [InlineData(FirstTwoStepsAhead, SecondAccountId, FirstAccountId)]
    [InlineData(SecondOneStepAhead, FirstAccountId, SecondAccountId)]
    [InlineData(SecondOneStepAhead, SecondAccountId, SecondAccountId)]
    public void ResolveAbsence_TwoPlayersAfterMoves_GivesTheWinToTheShorterPath(
        string squares,
        int absentAccountId,
        int expectedWinnerAccountId)
    {
        Match match = StartRankedTwoPlayerMatch();
        PlaySquares(match, squares, GameModeSampleFactory.ClassicBoardSize);
        match.Disconnect(absentAccountId, _disconnectedAt);

        match.ResolveAbsence(_fullDelayAway, GameModeSampleFactory.ClassicBoardSize);

        Participation winner = match.GetParticipation(expectedWinnerAccountId);
        Assert.Equal(ParticipationResult.Won, winner.Result);
    }

    [Fact]
    public void ResolveAbsence_EqualPaths_EndsInDraw()
    {
        Match match = StartRankedTwoPlayerMatch();
        PlaySquares(match, BothOneStepAhead, GameModeSampleFactory.ClassicBoardSize);
        match.Disconnect(SecondAccountId, _disconnectedAt);

        match.ResolveAbsence(_fullDelayAway, GameModeSampleFactory.ClassicBoardSize);

        IEnumerable<ParticipationResult?> results = ListResults(match);
        Assert.Equal(_bothDrawn, results);
    }

    [Fact]
    public void ResolveAbsence_OnlyOneWallPlaced_EndsInDraw()
    {
        Match match = StartRankedTwoPlayerMatch();
        PlaceCenterWall(match);
        match.Disconnect(SecondAccountId, _disconnectedAt);

        match.ResolveAbsence(_fullDelayAway, GameModeSampleFactory.ClassicBoardSize);

        IEnumerable<ParticipationResult?> results = ListResults(match);
        Assert.Equal(_bothDrawn, results);
    }

    [Fact]
    public void ResolveAbsence_QuickBoard_MeasuresThePathsOnTheQuickBoard()
    {
        Match match = StartQuickTwoPlayerMatch();
        PlaySquares(match, QuickFirstOneStepAheadAfterBothMoved, GameModeSampleFactory.QuickBoardSize);
        match.Disconnect(SecondAccountId, _disconnectedAt);

        match.ResolveAbsence(_fullDelayAway, GameModeSampleFactory.QuickBoardSize);

        Participation first = match.GetParticipation(FirstAccountId);
        Assert.Equal(ParticipationResult.Won, first.Result);
    }

    [Fact]
    public void ResolveAbsence_TwoPlayers_MarksOnlyTheAbsentAsDisconnected()
    {
        Match match = StartRankedTwoPlayerMatch();
        PlaySquares(match, FirstOneStepAhead, GameModeSampleFactory.ClassicBoardSize);
        match.Disconnect(SecondAccountId, _disconnectedAt);

        match.ResolveAbsence(_fullDelayAway, GameModeSampleFactory.ClassicBoardSize);

        IEnumerable<bool> disconnectedEnds = match.Participations.Select(
            participation => participation.HasEndedByDisconnection());
        Assert.Equal(_onlySecondDisconnected, disconnectedEnds);
    }

    [Fact]
    public void ResolveAbsence_TwoPlayers_ReturnsTheAbsentAccount()
    {
        Match match = StartRankedTwoPlayerMatch();
        match.Disconnect(SecondAccountId, _disconnectedAt);

        int absentAccountId = match.ResolveAbsence(_fullDelayAway, GameModeSampleFactory.ClassicBoardSize);

        Assert.Equal(SecondAccountId, absentAccountId);
    }

    [Fact]
    public void ResolveAbsence_CheckedLate_EndsWhenTheDelayRanOut()
    {
        Match match = StartRankedTwoPlayerMatch();
        match.Disconnect(SecondAccountId, _disconnectedAt);

        match.ResolveAbsence(_checkedLateAt, GameModeSampleFactory.ClassicBoardSize);

        Assert.Equal(_fullDelayAway, match.EndedAt);
    }

    [Fact]
    public void ResolveAbsence_BothOfTwoPlayersAway_ResolvesTheLongestAbsent()
    {
        Match match = StartRankedTwoPlayerMatch();
        match.Disconnect(SecondAccountId, _laterDisconnectedAt);
        match.Disconnect(FirstAccountId, _disconnectedAt);

        int absentAccountId = match.ResolveAbsence(_bothFullDelayAway, GameModeSampleFactory.ClassicBoardSize);

        Assert.Equal(FirstAccountId, absentAccountId);
    }

    [Fact]
    public void ResolveAbsence_TooSoon_ThrowsInvalidOperationException()
    {
        Match match = StartRankedTwoPlayerMatch();
        match.Disconnect(SecondAccountId, _disconnectedAt);

        Action resolve = () => match.ResolveAbsence(_halfMinuteAway, GameModeSampleFactory.ClassicBoardSize);

        Assert.Throws<InvalidOperationException>(resolve);
    }

    [Fact]
    public void ResolveAbsence_EveryOneOfFourPlayersAway_ThrowsInvalidOperationException()
    {
        Match match = StartRankedFourPlayerMatch();
        int[] accountIds = [FirstAccountId, SecondAccountId, ThirdAccountId, FourthAccountId];
        foreach (int accountId in accountIds)
        {
            match.Disconnect(accountId, _disconnectedAt);
        }

        Action resolve = () => match.ResolveAbsence(_fullDelayAway, GameModeSampleFactory.ClassicBoardSize);

        Assert.Throws<InvalidOperationException>(resolve);
    }

    [Fact]
    public void ResolveAbsence_FourPlayers_ReturnsTheAbsentAccount()
    {
        Match match = StartRankedFourPlayerMatch();
        match.Disconnect(ThirdAccountId, _disconnectedAt);

        int absentAccountId = match.ResolveAbsence(_fullDelayAway, GameModeSampleFactory.ClassicBoardSize);

        Assert.Equal(ThirdAccountId, absentAccountId);
    }

    [Fact]
    public void ResolveAbsence_FourPlayers_GivesTheWorstFreePlace()
    {
        Match match = StartRankedFourPlayerMatch();

        ResolveDisconnection(match, SecondAccountId);

        Participation second = match.GetParticipation(SecondAccountId);
        Assert.Equal(LastOfFourPlacement, second.Placement);
    }

    [Fact]
    public void ResolveAbsence_FourPlayers_KeepsTheMatchInProgress()
    {
        Match match = StartRankedFourPlayerMatch();

        ResolveDisconnection(match, SecondAccountId);

        Assert.Equal(MatchStatus.InProgress, match.Status);
    }

    [Fact]
    public void ResolveAbsence_FourPlayers_EndsTheParticipationByDisconnection()
    {
        Match match = StartRankedFourPlayerMatch();

        ResolveDisconnection(match, SecondAccountId);

        Participation second = match.GetParticipation(SecondAccountId);
        Assert.Equal(MatchEndReason.Disconnection, second.EndReason);
    }

    [Fact]
    public void ForgivePause_MatchInProgress_StartsTheTurnWhenItResumes()
    {
        Match match = StartRankedFourPlayerMatch();

        match.ForgivePause(_checkedLateAt);

        Assert.Equal(_checkedLateAt, match.TurnStartedAt);
    }

    [Fact]
    public void ForgivePause_TurnNotOpenYet_KeepsItsStart()
    {
        Match match = StartRankedFourPlayerMatch();
        DateTime turnStartedAt = match.TurnStartedAt;

        match.ForgivePause(_startedAt);

        Assert.Equal(turnStartedAt, match.TurnStartedAt);
    }

    [Fact]
    public void ForgivePause_AwayPlayer_WaitsTheWholeDelayAgain()
    {
        Match match = StartRankedFourPlayerMatch();
        match.Disconnect(SecondAccountId, _disconnectedAt);

        match.ForgivePause(_checkedLateAt);

        Assert.False(match.HasAbsenceToResolve(_checkedLateAt));
    }

    [Fact]
    public void ForgivePause_ConnectedPlayer_StaysConnected()
    {
        Match match = StartRankedFourPlayerMatch();

        match.ForgivePause(_checkedLateAt);

        Assert.True(match.GetParticipation(FirstAccountId).IsConnected);
    }

    [Fact]
    public void ForgivePause_FinishedMatch_ChangesNothing()
    {
        Match match = StartRankedFourPlayerMatch();
        match.Abandon(FirstAccountId, _abandonedAt);
        match.Abandon(SecondAccountId, _abandonedAt);
        match.Abandon(ThirdAccountId, _abandonedAt);
        DateTime turnStartedAt = match.TurnStartedAt;

        match.ForgivePause(_checkedLateAt);

        Assert.Equal(turnStartedAt, match.TurnStartedAt);
    }

    [Fact]
    public void ResolveAbsence_TurnOfTheAbsentCheckedLate_OpensNextTurnWhenItIsChecked()
    {
        Match match = StartRankedFourPlayerMatch();
        match.Disconnect(FirstAccountId, _disconnectedAt);

        match.ResolveAbsence(_checkedLateAt, GameModeSampleFactory.ClassicBoardSize);

        Assert.Equal(_checkedLateAt, match.TurnStartedAt);
    }

    [Fact]
    public void ResolveAbsence_TurnOfAnotherPlayer_KeepsTheTurnRunning()
    {
        Match match = StartRankedFourPlayerMatch();
        DateTime turnStartedAt = match.TurnStartedAt;
        match.Disconnect(SecondAccountId, _disconnectedAt);

        match.ResolveAbsence(_checkedLateAt, GameModeSampleFactory.ClassicBoardSize);

        Assert.Equal(turnStartedAt, match.TurnStartedAt);
    }

    [Fact]
    public void ResolveAbsence_TwoActiveOfFourPlayers_GivesTheOtherTheFirstPlace()
    {
        Match match = StartRankedFourPlayerMatch();
        match.Abandon(FirstAccountId, _abandonedAt);
        match.Abandon(SecondAccountId, _abandonedAt);

        ResolveDisconnection(match, ThirdAccountId);

        Participation fourth = match.GetParticipation(FourthAccountId);
        Assert.Equal(FirstPlacement, fourth.Placement);
    }

    [Fact]
    public void ResolveAbsence_TwoActiveOfFourPlayers_EndsTheMatchByDisconnection()
    {
        Match match = StartRankedFourPlayerMatch();
        match.Abandon(FirstAccountId, _abandonedAt);
        match.Abandon(SecondAccountId, _abandonedAt);

        ResolveDisconnection(match, ThirdAccountId);

        Assert.Equal(MatchEndReason.Disconnection, match.EndReason);
    }

    [Fact]
    public void ResolveAbsence_TwoActiveOfFourPlayersCheckedLate_EndsWhenTheDelayRanOut()
    {
        Match match = StartRankedFourPlayerMatch();
        match.Abandon(FirstAccountId, _abandonedAt);
        match.Abandon(SecondAccountId, _abandonedAt);
        match.Disconnect(ThirdAccountId, _disconnectedAt);

        match.ResolveAbsence(_checkedLateAt, GameModeSampleFactory.ClassicBoardSize);

        Assert.Equal(_fullDelayAway, match.EndedAt);
    }

    [Fact]
    public void ShouldAwardElo_RankedTwoPlayersEndedByDisconnection_ReturnsFalse()
    {
        Match match = StartRankedTwoPlayerMatch();
        ResolveDisconnection(match, SecondAccountId);

        bool shouldAwardElo = match.ShouldAwardElo();

        Assert.False(shouldAwardElo);
    }

    [Fact]
    public void ShouldAwardElo_RankedTwoPlayersEndedByAbandonment_ReturnsTrue()
    {
        Match match = StartRankedTwoPlayerMatch();
        match.Abandon(SecondAccountId, _abandonedAt);

        bool shouldAwardElo = match.ShouldAwardElo();

        Assert.True(shouldAwardElo);
    }

    [Fact]
    public void ShouldAwardElo_PrivateMatchEndedByAbandonment_ReturnsFalse()
    {
        Match match = StartPrivateTwoPlayerMatch();
        match.Abandon(SecondAccountId, _abandonedAt);

        bool shouldAwardElo = match.ShouldAwardElo();

        Assert.False(shouldAwardElo);
    }

    [Fact]
    public void ShouldAwardElo_RankedFourPlayersEndedByDisconnection_ReturnsTrue()
    {
        Match match = StartRankedFourPlayerMatch();
        match.Abandon(FirstAccountId, _abandonedAt);
        match.Abandon(SecondAccountId, _abandonedAt);
        ResolveDisconnection(match, ThirdAccountId);

        bool shouldAwardElo = match.ShouldAwardElo();

        Assert.True(shouldAwardElo);
    }

    [Fact]
    public void Rate_RankedTwoPlayersEndedByDisconnection_LeavesEveryFinalEloEmpty()
    {
        Match match = StartRankedTwoPlayerMatch();
        PlaySquares(match, FirstOneStepAhead, GameModeSampleFactory.ClassicBoardSize);
        ResolveDisconnection(match, SecondAccountId);

        match.Rate();

        IEnumerable<short?> finalElos = match.Participations.Select(participation => participation.FinalElo);
        Assert.Equal(_noFinalElos, finalElos);
    }

    [Fact]
    public void Rate_RankedFourPlayersAfterADisconnection_RatesTheWinnerWithoutTheDisconnectedPlayer()
    {
        Match match = FinishRankedFourPlayerMatchAfterSecondDisconnected();

        match.Rate();

        Participation first = match.GetParticipation(FirstAccountId);
        Assert.Equal(FirstPlaceWithoutDisconnectedElo, first.FinalElo);
    }

    [Fact]
    public void Rate_RankedFourPlayersAfterADisconnection_LeavesTheDisconnectedFinalEloEmpty()
    {
        Match match = FinishRankedFourPlayerMatchAfterSecondDisconnected();

        match.Rate();

        Participation second = match.GetParticipation(SecondAccountId);
        Assert.Null(second.FinalElo);
    }

    [Fact]
    public void Rate_LastPlayerWithoutRatedRivals_LeavesTheFinalEloEmpty()
    {
        Match match = StartRankedFourPlayerMatch();
        int[] absentAccountIds = [SecondAccountId, ThirdAccountId, FourthAccountId];
        foreach (int accountId in absentAccountIds)
        {
            match.Disconnect(accountId, _disconnectedAt);
        }

        for (int resolution = 0; resolution < absentAccountIds.Length; resolution++)
        {
            match.ResolveAbsence(_fullDelayAway, GameModeSampleFactory.ClassicBoardSize);
        }

        match.Rate();

        Participation first = match.GetParticipation(FirstAccountId);
        Assert.Null(first.FinalElo);
    }

    [Fact]
    public void FindDecidedFinalElo_DisconnectedFourPlayer_FindsNothing()
    {
        Match match = StartRankedFourPlayerMatch();
        ResolveDisconnection(match, SecondAccountId);

        Lookup<short> decidedElo = match.FindDecidedFinalElo(SecondAccountId);

        Assert.False(decidedElo.IsFound);
    }

    [Fact]
    public void PreviewAbandonment_AfterADisconnectedPlayerLeft_LeavesThatPlayerOutOfTheDuels()
    {
        Match match = StartRankedFourPlayerMatch();
        ResolveDisconnection(match, SecondAccountId);

        AbandonmentPreview preview = match.PreviewAbandonment(FourthAccountId, _checkedLateAt);

        Assert.Equal(LeaverWithoutDisconnectedElo, preview.FinalElo);
    }

    private static Match FinishRankedFourPlayerMatchAfterSecondDisconnected()
    {
        Match match = StartRankedFourPlayerMatch();
        ResolveDisconnection(match, SecondAccountId);
        match.Abandon(FourthAccountId, _checkedLateAt);
        match.Abandon(ThirdAccountId, _checkedLateAt);
        return match;
    }

    private static void ResolveDisconnection(Match match, int accountId)
    {
        match.Disconnect(accountId, _disconnectedAt);
        match.ResolveAbsence(_fullDelayAway, GameModeSampleFactory.ClassicBoardSize);
    }

    private static List<ParticipationResult?> ListResults(Match match)
    {
        IEnumerable<ParticipationResult?> results = match.Participations.Select(participation => participation.Result);
        return [.. results];
    }

    private static void PlaySquares(Match match, string squares, byte boardSize)
    {
        string[] squareNames = squares.Split(MoveSeparator);
        for (int moveIndex = 0; moveIndex < squareNames.Length; moveIndex++)
        {
            int accountId = _twoPlayerAccountIds[moveIndex % Match.TwoPlayerCount];
            short moveNumber = match.GetNextMoveNumber();
            BoardCoordinates destination = BoardLayout.ParseSquare(squareNames[moveIndex]);
            var pawnMove = new PawnMove(accountId, moveNumber, destination);
            match.MovePawn(pawnMove, boardSize, _movedAt);
        }
    }

    private static void PlaceCenterWall(Match match)
    {
        BoardCoordinates centerGroove = BoardLayout.ParseSquare(CenterGrooveSquare);
        var centerWall = new Wall(centerGroove, WallOrientation.Horizontal);
        var placement = new WallPlacement(FirstAccountId, Match.FirstMoveNumber, centerWall);
        match.PlaceWall(placement, GameModeSampleFactory.ClassicBoardSize, _movedAt);
    }

    private static Match StartRankedTwoPlayerMatch()
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        return StartRankedTwoPlayerMatch(classicMode);
    }

    private static Match StartQuickTwoPlayerMatch()
    {
        GameMode quickMode = GameModeSampleFactory.CreateQuick();
        return StartRankedTwoPlayerMatch(quickMode);
    }

    private static Match StartRankedTwoPlayerMatch(GameMode gameMode)
    {
        var format = new MatchFormat(gameMode, ClockMinutes);
        MatchEntrant[] entrants =
        [
            new(FirstAccountId, StartingElo),
            new(SecondAccountId, StartingElo),
        ];
        return Match.StartRanked(format, entrants, _startedAt);
    }

    private static Match StartPrivateTwoPlayerMatch()
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        var format = new MatchFormat(classicMode, ClockMinutes);
        MatchEntrant[] entrants =
        [
            new(FirstAccountId, EloRating: null),
            new(SecondAccountId, EloRating: null),
        ];
        return Match.StartPrivate(format, entrants, _startedAt);
    }

    private static Match StartRankedFourPlayerMatch()
    {
        GameMode fourPlayerMode = GameModeSampleFactory.CreateFourPlayers();
        var format = new MatchFormat(fourPlayerMode, ClockMinutes);
        MatchEntrant[] entrants =
        [
            new(FirstAccountId, EvenFourPlayerElo),
            new(SecondAccountId, StrongFourPlayerElo),
            new(ThirdAccountId, WeakFourPlayerElo),
            new(FourthAccountId, EvenFourPlayerElo),
        ];
        return Match.StartRanked(format, entrants, _startedAt);
    }
}
