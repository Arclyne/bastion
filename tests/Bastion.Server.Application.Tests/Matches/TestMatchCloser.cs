using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Matches.Moves;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Clock;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Tests.Fakes;
using Bastion.Server.Application.Tests.GameModes;
using Xunit;

namespace Bastion.Server.Application.Tests.Matches;

public sealed class TestMatchCloser
{
    private const int LeaverAccountId = 12;
    private const int WinnerAccountId = 13;
    private const int ThirdAccountId = 14;
    private const int FourthAccountId = 15;
    private const short StartingElo = 1000;
    private const short WinnerFinalElo = 1016;
    private const byte ClockMinutes = 5;
    private const int TwoStatistics = 2;
    private const int OneMatch = 1;
    private const int SevenMinutesInSeconds = 420;
    private const int FourStatistics = 4;
    private const short LeaverFourPlayerFinalElo = 984;
    private const short EloWonMeanwhile = 50;
    private const int CloserAccountId = 16;
    private const int AbsentAccountId = 17;
    private const int ThreeStatistics = 3;
    private const char MoveSeparator = ' ';
    private const string NoMoves = "";
    private const string ClassicCloserOneStepAhead = "e2";
    private const string QuickCloserOneStepAheadAfterBothMoved = "d2 d6 d3";

    private static readonly DateTime _startedAt = new(2026, 11, 19, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _endedAt = new(2026, 11, 19, 18, 7, 0, DateTimeKind.Utc);
    private static readonly DateTime _firstRetryAt = new(2026, 11, 19, 18, 7, 1, DateTimeKind.Utc);
    private static readonly DateTime _movedAt = new(2026, 11, 19, 18, 0, 30, DateTimeKind.Utc);
    private static readonly DateTime _disconnectedAt = new(2026, 11, 19, 18, 1, 0, DateTimeKind.Utc);
    private static readonly DateTime _absenceResolvedAt = _disconnectedAt + MatchConnectionPolicy.ReturnDelay;
    private static readonly int[] _closerThenAbsentAccountIds = [CloserAccountId, AbsentAccountId];
    private static readonly GameMode[] _twoPlayerModes =
    [
        GameModeSampleFactory.CreateClassic(),
        GameModeSampleFactory.CreateQuick(),
    ];

    private readonly FakeMatchRepository _matchRepository = new();
    private readonly FakeMatchEndNotifier _matchEndNotifier = new();
    private readonly MatchClosureStore _closureStore = new();
    private readonly MatchReviewLog _reviewLog = new();
    private readonly MatchCloser _matchCloser;

    public TestMatchCloser()
    {
        _matchCloser = new MatchCloser(_matchRepository, _matchEndNotifier, _closureStore, _reviewLog);
    }

    [Fact]
    public void CloseWithoutMove_RankedMatch_SavesWinnerFinalElo()
    {
        Match match = StartAbandonedRankedMatch();

        _matchCloser.CloseWithoutMove(match, LeaverAccountId, _endedAt);

        Participation winner = SaveAndFindParticipation(WinnerAccountId);
        Assert.Equal(WinnerFinalElo, winner.FinalElo);
    }

    [Fact]
    public void CloseWithoutMove_NoStoredStatistics_StartsBoth()
    {
        Match match = StartAbandonedRankedMatch();

        _matchCloser.CloseWithoutMove(match, LeaverAccountId, _endedAt);

        MatchClosure closure = _matchRepository.ClosuresSavedWithoutMove.Single();
        Assert.Equal(TwoStatistics, closure.StartedStatistics.Count);
    }

    [Fact]
    public void CloseWithoutMove_StoredStatistic_RecordsTheMatchInIt()
    {
        ModeStatistic stored = AddStoredStatistic(WinnerAccountId);
        Match match = StartAbandonedRankedMatch();

        _matchCloser.CloseWithoutMove(match, LeaverAccountId, _endedAt);

        Assert.Equal(OneMatch, stored.MatchesPlayed);
    }

    [Fact]
    public void CloseWithoutMove_StoredEloChangedMeanwhile_AddsOnlyThisMatchChange()
    {
        ModeStatistic stored = AddStoredStatistic(WinnerAccountId);
        stored.RecordMatch(ParticipationResult.Won, EloWonMeanwhile, _startedAt);
        Match match = StartAbandonedRankedMatch();

        _matchCloser.CloseWithoutMove(match, LeaverAccountId, _endedAt);

        const int ExpectedElo = WinnerFinalElo + EloWonMeanwhile;
        Assert.Equal(ExpectedElo, stored.EloRating);
    }

    [Fact]
    public void CloseWithoutMove_RankedFourPlayerMatch_StartsFourStatistics()
    {
        Match match = StartFinishedRankedFourPlayerMatch();

        _matchCloser.CloseWithoutMove(match, FourthAccountId, _endedAt);

        MatchClosure closure = _matchRepository.ClosuresSavedWithoutMove.Single();
        Assert.Equal(FourStatistics, closure.StartedStatistics.Count);
    }

    [Fact]
    public void CloseWithoutMove_RankedFourPlayerMatch_RatesFirstAndLastPlace()
    {
        Match match = StartFinishedRankedFourPlayerMatch();

        _matchCloser.CloseWithoutMove(match, FourthAccountId, _endedAt);

        Participation winner = SaveAndFindParticipation(WinnerAccountId);
        Participation leaver = SaveAndFindParticipation(LeaverAccountId);
        Assert.Equal((WinnerFinalElo, LeaverFourPlayerFinalElo), (winner.FinalElo, leaver.FinalElo));
    }

    [Fact]
    public void CloseWithoutMove_StoredStatistic_StartsOnlyTheMissingOne()
    {
        AddStoredStatistic(WinnerAccountId);
        Match match = StartAbandonedRankedMatch();

        _matchCloser.CloseWithoutMove(match, LeaverAccountId, _endedAt);

        MatchClosure closure = _matchRepository.ClosuresSavedWithoutMove.Single();
        Assert.Single(closure.StartedStatistics);
    }

    [Fact]
    public void CloseWithoutMove_RankedMatch_CountsLeaverAbandonment()
    {
        ModeStatistic leaverStatistic = AddStoredStatistic(LeaverAccountId);
        Match match = StartAbandonedRankedMatch();

        _matchCloser.CloseWithoutMove(match, LeaverAccountId, _endedAt);

        Assert.Equal(OneMatch, leaverStatistic.Abandonments);
    }

    [Fact]
    public void CloseWithoutMove_PrivateMatch_StartsNoStatistics()
    {
        Match match = StartPrivateMatch();
        match.Abandon(LeaverAccountId, _endedAt);

        _matchCloser.CloseWithoutMove(match, LeaverAccountId, _endedAt);

        MatchClosure closure = _matchRepository.ClosuresSavedWithoutMove.Single();
        Assert.Empty(closure.StartedStatistics);
    }

    [Fact]
    public void CloseWithoutMove_RankedMatchWithoutInitialElo_SavesNoFinalElo()
    {
        MatchFormat format = CreateClassicFormat();
        MatchEntrant[] entrants =
        [
            new(LeaverAccountId, EloRating: null),
            new(WinnerAccountId, EloRating: null),
        ];
        var match = Match.StartRanked(format, entrants, _startedAt);
        match.Abandon(LeaverAccountId, _endedAt);

        _matchCloser.CloseWithoutMove(match, LeaverAccountId, _endedAt);

        Participation winner = SaveAndFindParticipation(WinnerAccountId);
        Assert.Null(winner.FinalElo);
    }

    [Fact]
    public void CloseWithoutMove_MatchInProgress_ThrowsInvalidOperationException()
    {
        Match match = StartRankedMatch();

        Action close = () => _matchCloser.CloseWithoutMove(match, LeaverAccountId, _endedAt);

        Assert.Throws<InvalidOperationException>(close);
    }

    [Fact]
    public void CloseWithoutMove_ClosureNotSaved_ThrowsMatchClosurePendingException()
    {
        Match match = StartAbandonedRankedMatch();
        _matchRepository.ClosureSaveFailure = new MatchRepositoryException();

        Action close = () => _matchCloser.CloseWithoutMove(match, LeaverAccountId, _endedAt);

        Assert.Throws<MatchClosurePendingException>(close);
    }

    [Fact]
    public void CloseWithoutMove_ClosureNotSaved_KeepsItForTheFirstRetry()
    {
        Match match = StartAbandonedRankedMatch();
        _matchRepository.ClosureSaveFailure = new MatchRepositoryException();
        Action close = () => _matchCloser.CloseWithoutMove(match, LeaverAccountId, _endedAt);

        _ = Record.Exception(close);

        PendingMatchClosure keptClosure = _closureStore.Find(match.MatchId).GetValue();
        Assert.Equal(_firstRetryAt, keptClosure.NextAttemptAt);
    }

    [Fact]
    public void CloseWithoutMove_ClosureNotSaved_KeepsWhoDecidedTheMatch()
    {
        Match match = StartAbandonedRankedMatch();
        _matchRepository.ClosureSaveFailure = new MatchRepositoryException();
        Action close = () => _matchCloser.CloseWithoutMove(match, LeaverAccountId, _endedAt);

        _ = Record.Exception(close);

        PendingMatchClosure keptClosure = _closureStore.Find(match.MatchId).GetValue();
        Assert.Equal(LeaverAccountId, keptClosure.Ending.DecidingAccountId);
    }

    [Fact]
    public void CloseWithoutMove_SavedButUnconfirmed_KeepsNothing()
    {
        Match match = StartAbandonedRankedMatch();
        _matchRepository.MatchesById[match.MatchId] = match;
        _matchRepository.ClosureSaveFailure = new MatchRepositoryException();

        _matchCloser.CloseWithoutMove(match, LeaverAccountId, _endedAt);

        Assert.False(_closureStore.Find(match.MatchId).IsFound);
    }

    [Fact]
    public void CloseWithoutMove_FirstAttempt_DoesNotReadTheMatchAgain()
    {
        Match match = StartAbandonedRankedMatch();
        _matchRepository.MatchReadFailure = new MatchRepositoryException();

        _matchCloser.CloseWithoutMove(match, LeaverAccountId, _endedAt);

        Assert.Single(_matchRepository.ClosuresSavedWithoutMove);
    }

    [Fact]
    public void CloseWithoutMove_ClosureSaved_KeepsNothing()
    {
        Match match = StartAbandonedRankedMatch();

        _matchCloser.CloseWithoutMove(match, LeaverAccountId, _endedAt);

        Assert.False(_closureStore.Find(match.MatchId).IsFound);
    }

    [Fact]
    public void AnnounceEnd_TwoPlayers_NotifiesStandingsInTurnOrder()
    {
        Match match = StartAbandonedRankedMatch();
        byte[] expectedTurnOrders = [Match.FirstTurnOrder, Match.SecondTurnOrder];

        _matchCloser.AnnounceEnd(match, LeaverAccountId);

        NotifiedMatchEnd notified = _matchEndNotifier.NotifiedMatchEnds.Single();
        IEnumerable<byte> turnOrders = notified.Notice.Standings.Select(standing => standing.TurnOrder);
        Assert.Equal(expectedTurnOrders, turnOrders);
    }

    [Fact]
    public void AnnounceEnd_EndedSevenMinutesAfterStart_NotifiesPlayedSeconds()
    {
        Match match = StartAbandonedRankedMatch();

        _matchCloser.AnnounceEnd(match, LeaverAccountId);

        NotifiedMatchEnd notified = _matchEndNotifier.NotifiedMatchEnds.Single();
        Assert.Equal(SevenMinutesInSeconds, notified.Notice.PlayedSeconds);
    }

    [Fact]
    public void AnnounceEnd_RankedMatch_NotifiesRankedMatch()
    {
        Match match = StartAbandonedRankedMatch();

        _matchCloser.AnnounceEnd(match, LeaverAccountId);

        NotifiedMatchEnd notified = _matchEndNotifier.NotifiedMatchEnds.Single();
        Assert.True(notified.Notice.IsRanked);
    }

    [Fact]
    public void AnnounceDeparture_FourPlayersLeaverHadTurn_NotifiesNextTurn()
    {
        Match match = StartFourPlayerMatch();
        match.Abandon(LeaverAccountId, _endedAt);

        _matchCloser.AnnounceDeparture(match, LeaverAccountId, _endedAt);

        NotifiedParticipationEnd notified = _matchEndNotifier.NotifiedParticipationEnds.Single();
        Assert.Equal(Match.SecondTurnOrder, notified.Notice.NextTurnOrder);
    }

    [Fact]
    public void AnnounceDeparture_FourPlayersLeaver_NotifiesLeaverTurnOrder()
    {
        Match match = StartFourPlayerMatch();
        match.Abandon(LeaverAccountId, _endedAt);

        _matchCloser.AnnounceDeparture(match, LeaverAccountId, _endedAt);

        NotifiedParticipationEnd notified = _matchEndNotifier.NotifiedParticipationEnds.Single();
        Assert.Equal(Match.FirstTurnOrder, notified.Notice.DepartingTurnOrder);
    }

    [Fact]
    public void AnnounceDeparture_RankedFourPlayersLeaver_SaysItIsRanked()
    {
        Match match = StartRankedFourPlayerMatch();
        match.Abandon(LeaverAccountId, _endedAt);

        _matchCloser.AnnounceDeparture(match, LeaverAccountId, _endedAt);

        NotifiedParticipationEnd notified = _matchEndNotifier.NotifiedParticipationEnds.Single();
        Assert.True(notified.Notice.IsRanked);
    }

    [Fact]
    public void AnnounceDeparture_RankedFourPlayersLeaver_NotifiesLeaverDecidedElo()
    {
        Match match = StartRankedFourPlayerMatch();
        match.Abandon(LeaverAccountId, _endedAt);

        _matchCloser.AnnounceDeparture(match, LeaverAccountId, _endedAt);

        NotifiedParticipationEnd notified = _matchEndNotifier.NotifiedParticipationEnds.Single();
        PlayerStanding leaver = notified.Notice.Standings.Single(standing => standing.TurnOrder == Match.FirstTurnOrder);
        Assert.Equal(LeaverFourPlayerFinalElo, leaver.FinalElo);
    }

    [Fact]
    public void AnnounceDeparture_RankedFourPlayersLeaver_KeepsLeaverFinalEloUnsaved()
    {
        Match match = StartRankedFourPlayerMatch();
        match.Abandon(LeaverAccountId, _endedAt);

        _matchCloser.AnnounceDeparture(match, LeaverAccountId, _endedAt);

        Assert.Null(match.GetParticipation(LeaverAccountId).FinalElo);
    }

    [Fact]
    public void ExpireClock_TwoPlayers_SavesClosureWithoutMove()
    {
        Match match = StartRankedMatch();

        _matchCloser.ExpireClock(match, _endedAt);

        Assert.Single(_matchRepository.ClosuresSavedWithoutMove);
    }

    [Fact]
    public void ExpireClock_TwoPlayers_GivesTheRivalTheWin()
    {
        Match match = StartRankedMatch();

        _matchCloser.ExpireClock(match, _endedAt);

        Participation winner = SaveAndFindParticipation(WinnerAccountId);
        Assert.Equal(ParticipationResult.Won, winner.Result);
    }

    [Fact]
    public void ExpireClock_TwoPlayers_AnnouncesTimeoutDecidedByTimedOutPlayer()
    {
        Match match = StartRankedMatch();

        _matchCloser.ExpireClock(match, _endedAt);

        NotifiedMatchEnd notified = _matchEndNotifier.NotifiedMatchEnds.Single();
        Assert.Equal(Match.FirstTurnOrder, notified.Notice.DecidingTurnOrder);
    }

    [Fact]
    public void ExpireClock_FourPlayers_SavesDeparture()
    {
        Match match = StartFourPlayerMatch();

        _matchCloser.ExpireClock(match, _endedAt);

        Assert.Single(_matchRepository.MatchesSavedWithDeparture);
    }

    [Fact]
    public void ExpireClock_DepartureSavedButUnconfirmed_AnnouncesIt()
    {
        Match match = StartFourPlayerMatch();
        _matchRepository.MatchesById[match.MatchId] = match;
        _matchRepository.ChangeSaveFailure = new MatchRepositoryException();

        _matchCloser.ExpireClock(match, _endedAt);

        Assert.Single(_matchEndNotifier.NotifiedParticipationEnds);
    }

    [Fact]
    public void ExpireClock_DepartureNeverSaved_ThrowsTheFailure()
    {
        Match match = StartFourPlayerMatch();
        _matchRepository.MatchesById[match.MatchId] = StartFourPlayerMatch();
        _matchRepository.ChangeSaveFailure = new MatchRepositoryException();

        Action expireClock = () => _matchCloser.ExpireClock(match, _endedAt);

        Assert.Throws<MatchRepositoryException>(expireClock);
    }

    [Fact]
    public void ResolveAbsence_DepartureSavedButUnconfirmed_AnnouncesIt()
    {
        Match match = StartRankedFourPlayerMatchWithAbsentLeaver();
        _matchRepository.MatchesById[match.MatchId] = match;
        _matchRepository.ChangeSaveFailure = new MatchRepositoryException();

        _matchCloser.ResolveAbsence(match, _absenceResolvedAt);

        Assert.Single(_matchEndNotifier.NotifiedParticipationEnds);
    }

    [Fact]
    public void ExpireClock_FourPlayers_AnnouncesTimeoutDeparture()
    {
        Match match = StartFourPlayerMatch();

        _matchCloser.ExpireClock(match, _endedAt);

        NotifiedParticipationEnd notified = _matchEndNotifier.NotifiedParticipationEnds.Single();
        Assert.Equal(MatchEndReason.Timeout, notified.Notice.EndReason);
    }

    [Fact]
    public void ExpireClock_NextPlayerHasNothingToPlay_AnnouncesTheFollowingTurn()
    {
        Match match = BlockedPawnMatchFactory.CreateBeforeLastPawnMove(BlockedPawnMatchFactory.SingleWall);
        _matchRepository.ActiveGameMode = GameModeSampleFactory.CreateFourPlayers();
        DateTime clockRanOutAt = BlockedPawnMatchFactory.PlayedAt.AddMinutes(ClockMinutes);

        _matchCloser.ExpireClock(match, clockRanOutAt);

        NotifiedParticipationEnd notified = _matchEndNotifier.NotifiedParticipationEnds.Single();
        Assert.Equal(Match.SecondTurnOrder, notified.Notice.NextTurnOrder);
    }

    [Fact]
    public void ExpireClock_ClockLeft_ThrowsInvalidOperationException()
    {
        Match match = StartRankedMatch();

        Action expireClock = () => _matchCloser.ExpireClock(match, _startedAt);

        Assert.Throws<InvalidOperationException>(expireClock);
    }

    [Theory]
    [InlineData(NoMoves)]
    [InlineData(ClassicCloserOneStepAhead)]
    public void ResolveAbsence_TwoPlayers_StartsNoStatistics(string squares)
    {
        Match match = StartRankedMatchWithAbsentPlayer(GameModeCode.Classic, squares);

        _matchCloser.ResolveAbsence(match, _absenceResolvedAt);

        MatchClosure closure = _matchRepository.ClosuresSavedWithoutMove.Single();
        Assert.Empty(closure.StartedStatistics);
    }

    [Theory]
    [InlineData(NoMoves)]
    [InlineData(ClassicCloserOneStepAhead)]
    public void ResolveAbsence_TwoPlayersStoredStatistic_UpdatesNoStatistic(string squares)
    {
        Match match = StartRankedMatchWithAbsentPlayer(GameModeCode.Classic, squares);
        AddStoredStatistic(CloserAccountId);

        _matchCloser.ResolveAbsence(match, _absenceResolvedAt);

        MatchClosure closure = _matchRepository.ClosuresSavedWithoutMove.Single();
        Assert.Empty(closure.UpdatedStatistics);
    }

    [Theory]
    [InlineData(NoMoves)]
    [InlineData(ClassicCloserOneStepAhead)]
    public void ResolveAbsence_TwoPlayers_SavesNoFinalElo(string squares)
    {
        Match match = StartRankedMatchWithAbsentPlayer(GameModeCode.Classic, squares);

        _matchCloser.ResolveAbsence(match, _absenceResolvedAt);

        Participation closer = SaveAndFindParticipation(CloserAccountId);
        Assert.Null(closer.FinalElo);
    }

    [Fact]
    public void ResolveAbsence_NoMoves_EndsInDraw()
    {
        Match match = StartRankedMatchWithAbsentPlayer(GameModeCode.Classic, NoMoves);

        _matchCloser.ResolveAbsence(match, _absenceResolvedAt);

        Participation closer = SaveAndFindParticipation(CloserAccountId);
        Assert.Equal(ParticipationResult.Draw, closer.Result);
    }

    [Theory]
    [InlineData(GameModeCode.Classic, ClassicCloserOneStepAhead)]
    [InlineData(GameModeCode.Quick, QuickCloserOneStepAheadAfterBothMoved)]
    public void ResolveAbsence_AbsentFartherFromTheGoal_GivesTheCloserPlayerTheWin(GameModeCode code, string squares)
    {
        Match match = StartRankedMatchWithAbsentPlayer(code, squares);

        _matchCloser.ResolveAbsence(match, _absenceResolvedAt);

        Participation closer = SaveAndFindParticipation(CloserAccountId);
        Assert.Equal(ParticipationResult.Won, closer.Result);
    }

    [Fact]
    public void ResolveAbsence_TwoPlayers_AnnouncesDisconnection()
    {
        Match match = StartRankedMatchWithAbsentPlayer(GameModeCode.Classic, ClassicCloserOneStepAhead);

        _matchCloser.ResolveAbsence(match, _absenceResolvedAt);

        NotifiedMatchEnd notified = _matchEndNotifier.NotifiedMatchEnds.Single();
        Assert.Equal(MatchEndReason.Disconnection, notified.Notice.EndReason);
    }

    [Fact]
    public void ResolveAbsence_TwoPlayers_AnnouncesTheAbsentPlayerAsDeciding()
    {
        Match match = StartRankedMatchWithAbsentPlayer(GameModeCode.Classic, ClassicCloserOneStepAhead);

        _matchCloser.ResolveAbsence(match, _absenceResolvedAt);

        NotifiedMatchEnd notified = _matchEndNotifier.NotifiedMatchEnds.Single();
        Assert.Equal(Match.SecondTurnOrder, notified.Notice.DecidingTurnOrder);
    }

    [Fact]
    public void ResolveAbsence_FourPlayers_SavesDeparture()
    {
        Match match = StartRankedFourPlayerMatchWithAbsentLeaver();

        _matchCloser.ResolveAbsence(match, _absenceResolvedAt);

        Assert.Single(_matchRepository.MatchesSavedWithDeparture);
    }

    [Fact]
    public void ResolveAbsence_FourPlayers_AnnouncesDisconnectionDeparture()
    {
        Match match = StartRankedFourPlayerMatchWithAbsentLeaver();

        _matchCloser.ResolveAbsence(match, _absenceResolvedAt);

        NotifiedParticipationEnd notified = _matchEndNotifier.NotifiedParticipationEnds.Single();
        Assert.Equal(MatchEndReason.Disconnection, notified.Notice.EndReason);
    }

    [Fact]
    public void CloseWithoutMove_FourPlayersOneLeftByDisconnection_StartsStatisticsOnlyForTheOthers()
    {
        Match match = StartRankedFourPlayerMatchWithAbsentLeaver();
        _matchCloser.ResolveAbsence(match, _absenceResolvedAt);
        match.Abandon(ThirdAccountId, _absenceResolvedAt);
        match.Abandon(FourthAccountId, _absenceResolvedAt);

        _matchCloser.CloseWithoutMove(match, FourthAccountId, _absenceResolvedAt);

        MatchClosure closure = _matchRepository.ClosuresSavedWithoutMove.Single();
        Assert.Equal(ThreeStatistics, closure.StartedStatistics.Count);
    }

    [Fact]
    public void ResolveAbsence_PresentPlayers_ThrowsInvalidOperationException()
    {
        Match match = StartRankedMatch();

        Action resolveAbsence = () => _matchCloser.ResolveAbsence(match, _absenceResolvedAt);

        Assert.Throws<InvalidOperationException>(resolveAbsence);
    }

    [Fact]
    public void ExpireClock_TwoPlayers_SavesNoDepartureApart()
    {
        Match match = StartRankedMatch();

        _matchCloser.ExpireClock(match, _endedAt);

        Assert.Empty(_matchRepository.MatchesSavedWithDeparture);
    }

    [Fact]
    public void ResolveAbsence_TwoPlayers_SavesNoDepartureApart()
    {
        Match match = StartRankedMatchWithAbsentPlayer(GameModeCode.Classic, ClassicCloserOneStepAhead);

        _matchCloser.ResolveAbsence(match, _absenceResolvedAt);

        Assert.Empty(_matchRepository.MatchesSavedWithDeparture);
    }

    private Participation SaveAndFindParticipation(int accountId)
    {
        MatchClosure closure = _matchRepository.ClosuresSavedWithoutMove.Single();
        return closure.Match.GetParticipation(accountId);
    }

    private ModeStatistic AddStoredStatistic(int accountId)
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        var statistic = ModeStatistic.StartFor(accountId, classicMode.GameModeId);
        _matchRepository.StoredModeStatistics.Add(statistic);
        return statistic;
    }

    private Match StartRankedMatchWithAbsentPlayer(GameModeCode code, string squares)
    {
        GameMode gameMode = _twoPlayerModes.Single(mode => mode.Code == code);
        _matchRepository.ActiveGameMode = gameMode;
        var format = new MatchFormat(gameMode, ClockMinutes);
        MatchEntrant[] entrants =
        [
            new(CloserAccountId, StartingElo),
            new(AbsentAccountId, StartingElo),
        ];
        var match = Match.StartRanked(format, entrants, _startedAt);
        PlaySquares(match, squares, gameMode.BoardSize);
        match.Disconnect(AbsentAccountId, _disconnectedAt);
        return match;
    }

    private Match StartRankedFourPlayerMatchWithAbsentLeaver()
    {
        _matchRepository.ActiveGameMode = GameModeSampleFactory.CreateFourPlayers();
        Match match = StartRankedFourPlayerMatch();
        match.Disconnect(LeaverAccountId, _disconnectedAt);
        return match;
    }

    private static void PlaySquares(Match match, string squares, byte boardSize)
    {
        string[] squareNames = squares.Split(MoveSeparator, StringSplitOptions.RemoveEmptyEntries);
        for (int moveIndex = 0; moveIndex < squareNames.Length; moveIndex++)
        {
            int accountId = _closerThenAbsentAccountIds[moveIndex % Match.TwoPlayerCount];
            short moveNumber = match.GetNextMoveNumber();
            BoardCoordinates destination = BoardLayout.ParseSquare(squareNames[moveIndex]);
            var pawnMove = new PawnMove(accountId, moveNumber, destination);
            match.MovePawn(pawnMove, boardSize, _movedAt);
        }
    }

    private static Match StartAbandonedRankedMatch()
    {
        Match match = StartRankedMatch();
        match.Abandon(LeaverAccountId, _endedAt);
        return match;
    }

    private static Match StartRankedMatch()
    {
        MatchFormat format = CreateClassicFormat();
        MatchEntrant[] entrants = CreateTwoEntrants();
        return Match.StartRanked(format, entrants, _startedAt);
    }

    private static Match StartPrivateMatch()
    {
        MatchFormat format = CreateClassicFormat();
        MatchEntrant[] entrants = CreateTwoEntrants();
        return Match.StartPrivate(format, entrants, _startedAt);
    }

    private static MatchFormat CreateClassicFormat()
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        return new MatchFormat(classicMode, ClockMinutes);
    }

    private static MatchEntrant[] CreateTwoEntrants()
    {
        return
        [
            new MatchEntrant(LeaverAccountId, StartingElo),
            new MatchEntrant(WinnerAccountId, StartingElo),
        ];
    }

    private static Match StartFinishedRankedFourPlayerMatch()
    {
        Match match = StartRankedFourPlayerMatch();
        match.Abandon(LeaverAccountId, _endedAt);
        match.Abandon(ThirdAccountId, _endedAt);
        match.Abandon(FourthAccountId, _endedAt);
        return match;
    }

    private static Match StartRankedFourPlayerMatch()
    {
        GameMode fourPlayerMode = GameModeSampleFactory.CreateFourPlayers();
        var format = new MatchFormat(fourPlayerMode, ClockMinutes);
        MatchEntrant[] entrants =
        [
            new(LeaverAccountId, StartingElo),
            new(WinnerAccountId, StartingElo),
            new(ThirdAccountId, StartingElo),
            new(FourthAccountId, StartingElo),
        ];
        return Match.StartRanked(format, entrants, _startedAt);
    }

    private Match StartFourPlayerMatch()
    {
        GameMode fourPlayerMode = GameModeSampleFactory.CreateFourPlayers();
        _matchRepository.ActiveGameMode = fourPlayerMode;
        var format = new MatchFormat(fourPlayerMode, ClockMinutes);
        MatchEntrant[] entrants =
        [
            new(LeaverAccountId, EloRating: null),
            new(WinnerAccountId, EloRating: null),
            new(ThirdAccountId, EloRating: null),
            new(FourthAccountId, EloRating: null),
        ];
        return Match.StartPrivate(format, entrants, _startedAt);
    }
}
