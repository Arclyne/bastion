using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Matches.Draws;
using Bastion.Domain.Matches.Moves;
using Bastion.Domain.Matches.Walls;
using Bastion.Domain.Statistics;

namespace Bastion.Domain.Matches;

public class Match
{
    public const byte FirstTurnOrder = 1;
    public const byte SecondTurnOrder = 2;
    public const byte ThirdTurnOrder = 3;
    public const byte FourthTurnOrder = 4;
    public const int TwoPlayerCount = 2;
    public const short FirstMoveNumber = 1;

    private const int LastStandingPlayerCount = 1;
    private const int NotFoundIndex = -1;
    private const int NoMoves = 0;
    private const int NoDuels = 0;
    private const string PlacementsTakenMessage = "Every placement of the match is taken.";
    private const string AbsenceNotDueMessage = "Only a player away for the whole return delay can be taken out.";

    private readonly List<Participation> _participations = [];
    private readonly List<Move> _moves = [];
    private readonly List<DrawOffer> _drawOffers = [];

    private Match(MatchType matchType, MatchFormat format, DateTime startedAt)
    {
        GameModeId = format.GameMode.GameModeId;
        MatchType = matchType;
        Status = MatchStatus.InProgress;
        ClockMinutes = format.ClockMinutes;
        StartedAt = startedAt;
        TurnStartedAt = startedAt + MatchClockPolicy.OpeningDelay;
        CurrentTurnOrder = FirstTurnOrder;
    }

    private Match()
    {
    }

    private Match(Match source)
    {
        MatchId = source.MatchId;
        GameModeId = source.GameModeId;
        MatchType = source.MatchType;
        Status = source.Status;
        ClockMinutes = source.ClockMinutes;
        StartedAt = source.StartedAt;
        TurnStartedAt = source.TurnStartedAt;
        EndedAt = source.EndedAt;
        EndReason = source.EndReason;
        CurrentTurnOrder = source.CurrentTurnOrder;
        IEnumerable<Participation> copiedParticipations = source._participations
            .Select(participation => participation.CopyForPreview());
        _participations.AddRange(copiedParticipations);
        _moves.AddRange(source._moves);
        _drawOffers.AddRange(source._drawOffers);
    }

    public int MatchId { get; private set; }

    public byte GameModeId { get; private set; }

    public MatchType MatchType { get; private set; }

    public MatchStatus Status { get; private set; }

    public byte ClockMinutes { get; private set; }

    public DateTime StartedAt { get; private set; }

    public DateTime TurnStartedAt { get; private set; }

    public DateTime? EndedAt { get; private set; }

    public MatchEndReason? EndReason { get; private set; }

    public byte CurrentTurnOrder { get; private set; }

    public IReadOnlyCollection<Participation> Participations => _participations;

    public IReadOnlyCollection<Move> Moves => _moves;

    public IReadOnlyCollection<DrawOffer> DrawOffers => _drawOffers;

    public static Match StartRanked(
        MatchFormat format,
        IReadOnlyList<MatchEntrant> entrantsInTurnOrder,
        DateTime startedAt)
    {
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(entrantsInTurnOrder);

        var match = new Match(MatchType.Ranked, format, startedAt);
        match.SeatEntrants(entrantsInTurnOrder, format);
        return match;
    }

    public static Match StartPrivate(
        MatchFormat format,
        IReadOnlyList<MatchEntrant> entrantsInTurnOrder,
        DateTime startedAt)
    {
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(entrantsInTurnOrder);

        var match = new Match(MatchType.Private, format, startedAt);
        match.SeatEntrants(entrantsInTurnOrder, format);
        return match;
    }

    public bool CanBeAbandonedBy(int accountId)
    {
        return IsPlayedBy(accountId);
    }

    public bool IsPlayedBy(int accountId)
    {
        int participationIndex = FindActiveParticipationIndex(accountId);
        return participationIndex != NotFoundIndex;
    }

    public bool IsFinished()
    {
        return Status == MatchStatus.Finished;
    }

    public Participation GetParticipation(int accountId)
    {
        int participationIndex = FindParticipationIndex(accountId);
        if (participationIndex == NotFoundIndex)
        {
            throw new ArgumentOutOfRangeException(
                nameof(accountId),
                accountId,
                "The account does not play this match.");
        }

        return _participations[participationIndex];
    }

    public void Abandon(int abandoningAccountId, DateTime abandonedAt)
    {
        if (!CanBeAbandonedBy(abandoningAccountId))
        {
            throw new InvalidOperationException("Only a player of a match in progress can abandon it.");
        }

        if (IsTwoPlayerMatch())
        {
            EndTwoPlayerMatchByAbandonment(abandoningAccountId, abandonedAt);
            return;
        }

        LeaveFourPlayerMatch(abandoningAccountId, abandonedAt);
    }

    public void Disconnect(int accountId, DateTime disconnectedAt)
    {
        Participation disconnecting = GetActiveParticipation(accountId);
        disconnecting.Disconnect(disconnectedAt);
    }

    public void Reconnect(int accountId)
    {
        Participation reconnecting = GetActiveParticipation(accountId);
        reconnecting.Reconnect();
    }

    public void ReturnAfterEnd(int accountId)
    {
        Participation returning = GetParticipation(accountId);
        if (!returning.HasEnded())
        {
            throw new InvalidOperationException("The participation has not ended yet.");
        }

        returning.Reconnect();
    }

    public bool HasAbsenceToResolve(DateTime now)
    {
        if (Status != MatchStatus.InProgress)
        {
            return false;
        }

        List<Participation> activeParticipations = ListActiveParticipations();
        bool hasStayedAwayPlayer = activeParticipations.Exists(participation => participation.HasStayedAway(now));
        bool hasConnectedPlayer = activeParticipations.Exists(participation => participation.IsConnected);
        bool isTwoPlayerMatch = IsTwoPlayerMatch();
        return hasStayedAwayPlayer && (hasConnectedPlayer || isTwoPlayerMatch);
    }

    public int ResolveAbsence(DateTime now, byte boardSize)
    {
        if (!HasAbsenceToResolve(now))
        {
            throw new InvalidOperationException(AbsenceNotDueMessage);
        }

        Participation absent = FindLongestAbsentPlayer(now);
        DateTime decidedAt = FindDecisionTime(absent);
        if (!IsTwoPlayerMatch())
        {
            bool hadTurn = IsTurnOf(absent.AccountId);
            LeaveByDisconnection(absent, decidedAt);
            if (hadTurn)
            {
                StartTurnNoEarlierThan(now);
            }

            SkipBlockedPlayers(boardSize);
            return absent.AccountId;
        }

        if (_moves.Count == NoMoves)
        {
            FinishInDraw(MatchEndReason.Disconnection, decidedAt);
        }
        else
        {
            DecideByShortestPath(absent, boardSize, decidedAt);
        }

        absent.RecordDisconnection();
        return absent.AccountId;
    }

    public void RecoverAfterRestart(DateTime restartedAt)
    {
        if (Status != MatchStatus.InProgress)
        {
            return;
        }

        foreach (Participation participation in ListActiveParticipations())
        {
            participation.Disconnect(restartedAt);
        }

        StartTurnNoEarlierThan(restartedAt);
    }

    public void ForgivePause(DateTime resumedAt)
    {
        if (Status != MatchStatus.InProgress)
        {
            return;
        }

        IEnumerable<Participation> awayParticipations = ListActiveParticipations()
            .Where(participation => !participation.IsConnected);
        foreach (Participation participation in awayParticipations)
        {
            participation.Disconnect(resumedAt);
        }

        StartTurnNoEarlierThan(resumedAt);
    }

    public Lookup<DrawOfferRejection> FindDrawOfferRejection(int accountId)
    {
        if (!IsPlayedBy(accountId))
        {
            throw new InvalidOperationException("Only a player of a match in progress can offer a draw.");
        }

        if (!IsTwoPlayerMatch())
        {
            var notTwoPlayers = new DrawOfferRejection(DrawOfferRejectionReason.NotTwoPlayers, 0);
            return Lookup.Found(notTwoPlayers);
        }

        if (HasPendingDrawOfferFrom(accountId))
        {
            var alreadyOffered = new DrawOfferRejection(DrawOfferRejectionReason.AlreadyOffered, 0);
            return Lookup.Found(alreadyOffered);
        }

        int movesLeft = CountMovesBeforeNextDrawOffer(accountId);
        if (movesLeft > 0 && !HasPendingDrawOfferFor(accountId))
        {
            var tooSoon = new DrawOfferRejection(DrawOfferRejectionReason.TooSoon, movesLeft);
            return Lookup.Found(tooSoon);
        }

        return Lookup.Missing<DrawOfferRejection>($"AccountId={accountId}");
    }

    public DrawOfferOutcome OfferDraw(int accountId, DateTime offeredAt)
    {
        Lookup<DrawOfferRejection> foundRejection = FindDrawOfferRejection(accountId);
        if (foundRejection.IsFound)
        {
            DrawOfferRejection rejection = foundRejection.GetValue();
            throw new InvalidOperationException($"The draw cannot be offered. Reason={rejection.Reason}");
        }

        if (HasPendingDrawOfferFor(accountId))
        {
            AcceptDraw(accountId, offeredAt);
            return DrawOfferOutcome.Agreed;
        }

        short nextMoveNumber = GetNextMoveNumber();
        var drawOffer = new DrawOffer(accountId, nextMoveNumber, offeredAt);
        _drawOffers.Add(drawOffer);
        return DrawOfferOutcome.Offered;
    }

    public bool HasPendingDrawOfferFrom(int accountId)
    {
        return _drawOffers.Exists(drawOffer => drawOffer.IsPending() && drawOffer.OffererId == accountId);
    }

    public bool HasPendingDrawOfferFor(int accountId)
    {
        return _drawOffers.Exists(drawOffer => drawOffer.IsPending() && drawOffer.OffererId != accountId);
    }

    public int CountMovesBeforeNextDrawOffer(int accountId)
    {
        DrawOffer? lastOffer = _drawOffers
            .Where(drawOffer => drawOffer.OffererId == accountId)
            .OrderByDescending(drawOffer => drawOffer.MoveNumber)
            .FirstOrDefault();
        if (lastOffer is null)
        {
            return 0;
        }

        int ownMovesSinceOffer = _moves.Count(
            playedMove => playedMove.AccountId == accountId && playedMove.MoveNumber >= lastOffer.MoveNumber);
        return Math.Max(MatchDrawPolicy.OwnMovesBetweenOffers - ownMovesSinceOffer, 0);
    }

    public void AcceptDraw(int accountId, DateTime acceptedAt)
    {
        DrawOffer pendingOffer = GetPendingDrawOfferFor(accountId);
        pendingOffer.Accept(acceptedAt);
        FinishInDraw(MatchEndReason.Draw, acceptedAt);
    }

    public void RejectDraw(int accountId, DateTime rejectedAt)
    {
        DrawOffer pendingOffer = GetPendingDrawOfferFor(accountId);
        pendingOffer.Reject(rejectedAt);
    }

    public AbandonmentPreview PreviewAbandonment(int abandoningAccountId, DateTime abandonedAt)
    {
        if (!CanBeAbandonedBy(abandoningAccountId))
        {
            throw new InvalidOperationException("Only a player of a match in progress can preview its abandonment.");
        }

        var abandonedCopy = new Match(this);
        abandonedCopy.Abandon(abandoningAccountId, abandonedAt);
        Participation leaver = abandonedCopy.GetParticipation(abandoningAccountId);
        if (abandonedCopy.CanBeRated())
        {
            abandonedCopy.Rate();
        }
        else if (abandonedCopy.CanRateDeparture())
        {
            abandonedCopy.RateParticipation(leaver);
        }

        int activePlayerCount = abandonedCopy.CountActivePlayers();
        bool isRanked = MatchType == MatchType.Ranked;
        return new AbandonmentPreview
        {
            IsRanked = isRanked,
            InitialElo = leaver.InitialElo,
            FinalElo = leaver.FinalElo,
            Placement = leaver.Placement,
            ActivePlayerCount = activePlayerCount,
        };
    }

    public Participation GetTurnParticipation()
    {
        int participationIndex = _participations.FindIndex(
            participation => participation.TurnOrder == CurrentTurnOrder);
        if (participationIndex == NotFoundIndex)
        {
            throw new InvalidOperationException("No participation has the current turn.");
        }

        return _participations[participationIndex];
    }

    public bool HasClockRunOut(DateTime now)
    {
        if (Status != MatchStatus.InProgress)
        {
            return false;
        }

        Participation turnParticipation = GetTurnParticipation();
        if (turnParticipation.RemainingClockMilliseconds is null)
        {
            return false;
        }

        TimeSpan elapsedTime = now - TurnStartedAt;
        return elapsedTime.TotalMilliseconds >= turnParticipation.RemainingClockMilliseconds.Value;
    }

    public void ExpireClock(DateTime now)
    {
        if (!HasClockRunOut(now))
        {
            throw new InvalidOperationException("Only a clock that has run out can expire.");
        }

        Participation timedOut = GetTurnParticipation();
        int remainingMilliseconds = timedOut.RemainingClockMilliseconds.GetValueOrDefault();
        DateTime ranOutAt = TurnStartedAt.AddMilliseconds(remainingMilliseconds);
        timedOut.RunOutOfClock();
        if (IsTwoPlayerMatch())
        {
            Participation rival = _participations.First(participation => participation.AccountId != timedOut.AccountId);
            FinishTwoPlayerMatch(rival.AccountId, MatchEndReason.Timeout, ranOutAt);
            return;
        }

        byte placement = FindWorstFreePlacement();
        timedOut.Leave(MatchEndReason.Timeout, placement);
        EndOrPassTurnAfter(timedOut, MatchEndReason.Timeout, ranOutAt);
        StartTurnNoEarlierThan(now);
    }

    public short GetNextMoveNumber()
    {
        int nextMoveNumber = _moves.Count + FirstMoveNumber;
        short moveNumber = (short)nextMoveNumber;
        return moveNumber;
    }

    public bool IsTurnOf(int accountId)
    {
        int participationIndex = FindActiveParticipationIndex(accountId);
        if (participationIndex == NotFoundIndex)
        {
            return false;
        }

        Participation participation = _participations[participationIndex];
        return participation.TurnOrder == CurrentTurnOrder;
    }

    public Board BuildBoard(byte boardSize)
    {
        List<Participation> activeParticipations = ListActiveParticipations();
        var pawnsByTurnOrder = new Dictionary<byte, BoardCoordinates>(activeParticipations.Count);
        foreach (Participation participation in activeParticipations)
        {
            pawnsByTurnOrder[participation.TurnOrder] = FindPawnCoordinates(participation, boardSize);
        }

        List<Wall> walls = ListPlacedWalls();
        return new Board(boardSize, pawnsByTurnOrder, walls);
    }

    public IReadOnlyList<BoardCoordinates> ListReachableSquares(int accountId, byte boardSize)
    {
        int participationIndex = FindActiveParticipationIndex(accountId);
        if (participationIndex == NotFoundIndex)
        {
            return [];
        }

        Participation participation = _participations[participationIndex];
        Board board = BuildBoard(boardSize);
        IReadOnlyList<BoardCoordinates> reachableSquares = PawnMovePolicy.ListReachableSquares(
            board,
            participation.TurnOrder);
        return reachableSquares;
    }

    public void MovePawn(PawnMove pawnMove, byte boardSize, DateTime playedAt)
    {
        ArgumentNullException.ThrowIfNull(pawnMove);

        EnsureClockLeft(playedAt);
        EnsurePawnCanMove(pawnMove, boardSize);
        Participation mover = GetParticipation(pawnMove.AccountId);
        MoveTiming timing = MeasureTurn(playedAt);
        var playedMove = new Move(pawnMove, mover.CurrentSquare, timing);
        RecordMove(mover, playedMove);
        string destinationSquare = BoardLayout.ToSquare(pawnMove.Destination);
        mover.MoveTo(destinationSquare);
        bool hasReachedGoal = BoardLayout.IsGoal(boardSize, mover.TurnOrder, pawnMove.Destination);
        if (hasReachedGoal && IsTwoPlayerMatch())
        {
            FinishTwoPlayerMatch(mover.AccountId, MatchEndReason.Goal, playedAt);
            return;
        }

        if (hasReachedGoal)
        {
            ClassifyAtGoal(mover, playedAt);
        }
        else
        {
            PassTurnFrom(mover.TurnOrder, playedAt);
        }

        SkipBlockedPlayers(boardSize);
    }

    public bool CanBeRated()
    {
        bool isFinishedRanked = MatchType == MatchType.Ranked && IsFinished();
        return isFinishedRanked && _participations.All(participation => participation.InitialElo.HasValue);
    }

    public bool ShouldAwardElo()
    {
        bool isRanked = MatchType == MatchType.Ranked;
        bool isDecidedByDisconnection = EndReason == MatchEndReason.Disconnection && IsTwoPlayerMatch();
        return isRanked && !isDecidedByDisconnection;
    }

    public void Rate()
    {
        if (!CanBeRated())
        {
            throw new InvalidOperationException(
                "Only a finished ranked match whose players have an initial elo can be rated.");
        }

        foreach (Participation participation in _participations)
        {
            RateParticipation(participation);
        }
    }

    public Lookup<short> FindDecidedFinalElo(int accountId)
    {
        Participation participation = GetParticipation(accountId);
        bool isRated = MatchType == MatchType.Ranked
            && _participations.All(candidate => candidate.InitialElo.HasValue);
        if (!isRated || !participation.Result.HasValue)
        {
            return Lookup.Missing<short>($"AccountId={accountId}");
        }

        Lookup<short> finalElo = CalculateFinalElo(participation);
        return finalElo;
    }

    public bool HasAbandoned(int accountId)
    {
        Participation participation = GetParticipation(accountId);
        if (participation.EndReason == MatchEndReason.Abandonment)
        {
            return true;
        }

        bool isLostDuel = IsTwoPlayerMatch() && participation.Result == ParticipationResult.Lost;
        return isLostDuel && EndReason == MatchEndReason.Abandonment;
    }

    public int CountActivePlayers()
    {
        List<Participation> activeParticipations = ListActiveParticipations();
        return activeParticipations.Count;
    }

    public Lookup<WallRejection> FindWallRejection(WallPlacement placement, byte boardSize)
    {
        ArgumentNullException.ThrowIfNull(placement);

        int placerIndex = FindActiveParticipationIndex(placement.AccountId);
        if (placerIndex == NotFoundIndex)
        {
            throw new InvalidOperationException("Only a player of a match in progress can place a wall.");
        }

        Participation placer = _participations[placerIndex];
        if (!placer.HasWallsLeft())
        {
            var noWallsLeft = new WallRejection(WallRejectionReason.NoWallsLeft, BlockedTurnOrder: null);
            return Lookup.Found(noWallsLeft);
        }

        Board board = BuildBoard(boardSize);
        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, placement.Wall);
        return foundRejection;
    }

    public void PlaceWall(WallPlacement placement, byte boardSize, DateTime playedAt)
    {
        ArgumentNullException.ThrowIfNull(placement);

        EnsureClockLeft(playedAt);
        EnsureExpectedMove(placement.AccountId, placement.MoveNumber);
        Lookup<WallRejection> foundRejection = FindWallRejection(placement, boardSize);
        if (foundRejection.IsFound)
        {
            WallRejection rejection = foundRejection.GetValue();
            throw new InvalidOperationException($"The wall cannot be placed. Reason={rejection.Reason}");
        }

        Participation placer = GetParticipation(placement.AccountId);
        MoveTiming timing = MeasureTurn(playedAt);
        var playedMove = new Move(placement, timing);
        RecordMove(placer, playedMove);
        placer.SpendWall();
        PassTurnFrom(placer.TurnOrder, playedAt);
        SkipBlockedPlayers(boardSize);
    }

    public void SkipBlockedPlayers(byte boardSize)
    {
        if (Status != MatchStatus.InProgress)
        {
            return;
        }

        Board board = BuildBoard(boardSize);
        Participation nextPlayer = ListActiveParticipations()
            .OrderBy(participation => participation.TurnOrder < CurrentTurnOrder)
            .First(participation => TurnPolicy.CanPlay(board, participation));
        CurrentTurnOrder = nextPlayer.TurnOrder;
    }

    private void SeatEntrants(IReadOnlyList<MatchEntrant> entrantsInTurnOrder, MatchFormat format)
    {
        if (entrantsInTurnOrder.Count != format.GameMode.PlayerCount)
        {
            throw new ArgumentException(
                "The number of entrants differs from the player count of the game mode.",
                nameof(entrantsInTurnOrder));
        }

        for (int entrantIndex = 0; entrantIndex < entrantsInTurnOrder.Count; entrantIndex++)
        {
            int turnOrderNumber = FirstTurnOrder + entrantIndex;
            byte turnOrder = (byte)turnOrderNumber;
            MatchEntrant entrant = entrantsInTurnOrder[entrantIndex];
            var participation = new Participation(entrant, turnOrder, format);
            _participations.Add(participation);
        }
    }

    private int FindActiveParticipationIndex(int accountId)
    {
        if (Status != MatchStatus.InProgress)
        {
            return NotFoundIndex;
        }

        int participationIndex = FindParticipationIndex(accountId);
        if (participationIndex == NotFoundIndex || _participations[participationIndex].HasEnded())
        {
            return NotFoundIndex;
        }

        return participationIndex;
    }

    private Participation GetActiveParticipation(int accountId)
    {
        int participationIndex = FindActiveParticipationIndex(accountId);
        if (participationIndex == NotFoundIndex)
        {
            throw new InvalidOperationException("Only a player of a match in progress can change connection.");
        }

        return _participations[participationIndex];
    }

    private int FindParticipationIndex(int accountId)
    {
        return _participations.FindIndex(participation => participation.AccountId == accountId);
    }

    private bool IsTwoPlayerMatch()
    {
        return _participations.Count == TwoPlayerCount;
    }

    private Participation FindLongestAbsentPlayer(DateTime now)
    {
        Participation absent = ListActiveParticipations()
            .Where(participation => participation.HasStayedAway(now))
            .OrderBy(participation => participation.DisconnectedAt)
            .First();
        return absent;
    }

    private static DateTime FindDecisionTime(Participation absent)
    {
        DateTime disconnectedAt = absent.DisconnectedAt.GetValueOrDefault();
        DateTime decidedAt = disconnectedAt + MatchConnectionPolicy.ReturnDelay;
        return decidedAt;
    }

    private void DecideByShortestPath(Participation absent, byte boardSize, DateTime decidedAt)
    {
        Participation rival = _participations.First(participation => participation.AccountId != absent.AccountId);
        Board board = BuildBoard(boardSize);
        int absentPathLength = MeasurePathToGoal(board, absent);
        int rivalPathLength = MeasurePathToGoal(board, rival);
        if (absentPathLength == rivalPathLength)
        {
            FinishInDraw(MatchEndReason.Disconnection, decidedAt);
            return;
        }

        int winnerAccountId = absentPathLength < rivalPathLength ? absent.AccountId : rival.AccountId;
        FinishTwoPlayerMatch(winnerAccountId, MatchEndReason.Disconnection, decidedAt);
    }

    private static int MeasurePathToGoal(Board board, Participation participation)
    {
        int pathLength = PathPolicy.MeasureShortestPath(board, participation.TurnOrder);
        if (pathLength == PathPolicy.NoPath)
        {
            throw new InvalidOperationException("Every pawn in play keeps a path to its goal.");
        }

        return pathLength;
    }

    private void LeaveByDisconnection(Participation absent, DateTime leftAt)
    {
        byte placement = FindWorstFreePlacement();
        absent.Leave(MatchEndReason.Disconnection, placement);
        EndOrPassTurnAfter(absent, MatchEndReason.Disconnection, leftAt);
    }

    private void FinishInDraw(MatchEndReason endReason, DateTime endedAt)
    {
        foreach (Participation participation in _participations)
        {
            participation.Finish(ParticipationResult.Draw);
        }

        Finish(endReason, endedAt);
    }

    private void EndTwoPlayerMatchByAbandonment(int abandoningAccountId, DateTime endedAt)
    {
        Participation rival = _participations.First(participation => participation.AccountId != abandoningAccountId);
        FinishTwoPlayerMatch(rival.AccountId, MatchEndReason.Abandonment, endedAt);
    }

    private void FinishTwoPlayerMatch(int winnerAccountId, MatchEndReason endReason, DateTime endedAt)
    {
        foreach (Participation participation in _participations)
        {
            bool isWinner = participation.AccountId == winnerAccountId;
            participation.Finish(isWinner ? ParticipationResult.Won : ParticipationResult.Lost);
        }

        Finish(endReason, endedAt);
    }

    private void Finish(MatchEndReason endReason, DateTime endedAt)
    {
        ExpirePendingDrawOffers(endedAt);
        Status = MatchStatus.Finished;
        EndedAt = endedAt;
        EndReason = endReason;
    }

    private void LeaveFourPlayerMatch(int abandoningAccountId, DateTime abandonedAt)
    {
        Participation abandoning = GetParticipation(abandoningAccountId);
        byte placement = FindWorstFreePlacement();
        abandoning.Leave(MatchEndReason.Abandonment, placement);
        EndOrPassTurnAfter(abandoning, MatchEndReason.Abandonment, abandonedAt);
    }

    private void ClassifyAtGoal(Participation arriving, DateTime arrivedAt)
    {
        byte placement = FindBestFreePlacement();
        arriving.ReachGoal(placement);
        EndOrPassTurnAfter(arriving, MatchEndReason.Goal, arrivedAt);
    }

    private void EndOrPassTurnAfter(Participation departing, MatchEndReason endReason, DateTime departedAt)
    {
        List<Participation> activeParticipations = ListActiveParticipations();
        if (activeParticipations.Count > LastStandingPlayerCount)
        {
            PassTurnFrom(departing.TurnOrder, departedAt);
            return;
        }

        Participation lastStanding = activeParticipations.Single();
        byte placement = FindBestFreePlacement();
        lastStanding.TakePlacement(placement);
        Finish(endReason, departedAt);
    }

    private void StartTurnNoEarlierThan(DateTime startedAt)
    {
        if (startedAt > TurnStartedAt)
        {
            TurnStartedAt = startedAt;
        }
    }

    private byte FindBestFreePlacement()
    {
        int lastPlacement = _participations.Count;
        for (int placementNumber = Participation.FirstPlacement; placementNumber <= lastPlacement; placementNumber++)
        {
            byte placement = (byte)placementNumber;
            if (!IsPlacementTaken(placement))
            {
                return placement;
            }
        }

        throw new InvalidOperationException(PlacementsTakenMessage);
    }

    private byte FindWorstFreePlacement()
    {
        int lastPlacement = _participations.Count;
        for (int placementNumber = lastPlacement; placementNumber >= Participation.FirstPlacement; placementNumber--)
        {
            byte placement = (byte)placementNumber;
            if (!IsPlacementTaken(placement))
            {
                return placement;
            }
        }

        throw new InvalidOperationException(PlacementsTakenMessage);
    }

    private bool IsPlacementTaken(byte placement)
    {
        return _participations.Any(participation => participation.Placement == placement);
    }

    private bool CanRateDeparture()
    {
        bool isRankedInProgress = MatchType == MatchType.Ranked && !IsFinished();
        return isRankedInProgress && _participations.All(participation => participation.InitialElo.HasValue);
    }

    private void RateParticipation(Participation participation)
    {
        Lookup<short> finalElo = CalculateFinalElo(participation);
        if (!finalElo.IsFound)
        {
            return;
        }

        short ratedElo = finalElo.GetValue();
        participation.RecordFinalElo(ratedElo);
    }

    private Lookup<short> CalculateFinalElo(Participation participation)
    {
        List<EloDuel> duels = ListEloDuels(participation);
        if (participation.HasEndedByDisconnection() || duels.Count == NoDuels)
        {
            return Lookup.Missing<short>($"AccountId={participation.AccountId}");
        }

        short ownElo = participation.InitialElo.GetValueOrDefault();
        short finalElo = EloPolicy.CalculateFinalElo(ownElo, duels);
        return Lookup.Found(finalElo);
    }

    private List<EloDuel> ListEloDuels(Participation participation)
    {
        IEnumerable<EloDuel> duels = _participations
            .Where(rival => rival.AccountId != participation.AccountId)
            .Where(rival => !rival.HasEndedByDisconnection())
            .Select(rival => CreateDuel(participation, rival));
        List<EloDuel> ownDuels = [.. duels];
        return ownDuels;
    }

    private EloDuel CreateDuel(Participation participation, Participation rival)
    {
        short rivalElo = rival.InitialElo.GetValueOrDefault();
        if (IsTwoPlayerMatch())
        {
            ParticipationResult result = participation.Result.GetValueOrDefault();
            return new EloDuel(rivalElo, result);
        }

        bool isPlacedAbove = rival.Placement.HasValue
            ? participation.Placement < rival.Placement
            : participation.EndReason == MatchEndReason.Goal;
        ParticipationResult resultAgainstRival = isPlacedAbove ? ParticipationResult.Won : ParticipationResult.Lost;
        return new EloDuel(rivalElo, resultAgainstRival);
    }

    private void PassTurnFrom(byte turnOrder, DateTime turnEndedAt)
    {
        if (CurrentTurnOrder != turnOrder)
        {
            return;
        }

        TurnStartedAt = turnEndedAt;

        List<Participation> activeParticipations = ListActiveParticipations();
        Participation nextPlayer = activeParticipations.FirstOrDefault(
            participation => participation.TurnOrder > turnOrder)
            ?? activeParticipations.First();
        CurrentTurnOrder = nextPlayer.TurnOrder;
    }

    private List<Participation> ListActiveParticipations()
    {
        IEnumerable<Participation> activeParticipations = _participations
            .Where(participation => !participation.HasEnded())
            .OrderBy(participation => participation.TurnOrder);
        return [.. activeParticipations];
    }

    private BoardCoordinates FindPawnCoordinates(Participation participation, byte boardSize)
    {
        Move? lastPawnMove = _moves
            .Where(playedMove => playedMove.AccountId == participation.AccountId
                && playedMove.MoveType == MoveType.PawnMove)
            .OrderBy(playedMove => playedMove.MoveNumber)
            .LastOrDefault();
        if (lastPawnMove is null)
        {
            BoardCoordinates startingCoordinates = BoardLayout.GetStartingCoordinates(
                boardSize,
                participation.TurnOrder);
            return startingCoordinates;
        }

        BoardCoordinates destination = lastPawnMove.GetDestination();
        return destination;
    }

    private List<Wall> ListPlacedWalls()
    {
        IEnumerable<Wall> placedWalls = _moves
            .Where(playedMove => playedMove.MoveType == MoveType.Wall)
            .Select(playedMove => playedMove.GetWall());
        return [.. placedWalls];
    }

    private void EnsureClockLeft(DateTime playedAt)
    {
        if (HasClockRunOut(playedAt))
        {
            throw new InvalidOperationException("The clock of the player who has the turn ran out.");
        }
    }

    private void EnsurePawnCanMove(PawnMove pawnMove, byte boardSize)
    {
        EnsureExpectedMove(pawnMove.AccountId, pawnMove.MoveNumber);
        IReadOnlyList<BoardCoordinates> reachableSquares = ListReachableSquares(pawnMove.AccountId, boardSize);
        if (!reachableSquares.Contains(pawnMove.Destination))
        {
            throw new InvalidOperationException("The pawn cannot reach that square.");
        }
    }

    private void EnsureExpectedMove(int accountId, short moveNumber)
    {
        if (!IsTurnOf(accountId) || moveNumber != GetNextMoveNumber())
        {
            throw new InvalidOperationException("Only the player who has the turn can make the expected move.");
        }
    }

    private MoveTiming MeasureTurn(DateTime playedAt)
    {
        int timeSpentMilliseconds = GetTimeSpentMilliseconds(playedAt);
        return new MoveTiming(timeSpentMilliseconds, playedAt);
    }

    private int GetTimeSpentMilliseconds(DateTime playedAt)
    {
        TimeSpan elapsedTime = playedAt - TurnStartedAt;
        double elapsedMilliseconds = Math.Max(elapsedTime.TotalMilliseconds, 0);
        int timeSpentMilliseconds = (int)elapsedMilliseconds;
        return timeSpentMilliseconds;
    }

    private void RecordMove(Participation player, Move playedMove)
    {
        _moves.Add(playedMove);
        player.SpendClock(playedMove.TimeSpentMilliseconds);
        IEnumerable<DrawOffer> offersToPlayer = _drawOffers.Where(
            drawOffer => drawOffer.IsPending() && drawOffer.OffererId != player.AccountId);
        foreach (DrawOffer offerToPlayer in offersToPlayer)
        {
            offerToPlayer.Expire(playedMove.PlayedAt);
        }
    }

    private DrawOffer GetPendingDrawOfferFor(int accountId)
    {
        if (!IsPlayedBy(accountId))
        {
            throw new InvalidOperationException("Only a player of a match in progress can answer a draw offer.");
        }

        DrawOffer? pendingOffer = _drawOffers.Find(
            drawOffer => drawOffer.IsPending() && drawOffer.OffererId != accountId);
        return pendingOffer ?? throw new InvalidOperationException("There is no draw offer to answer.");
    }

    private void ExpirePendingDrawOffers(DateTime expiredAt)
    {
        IEnumerable<DrawOffer> pendingOffers = _drawOffers.Where(drawOffer => drawOffer.IsPending());
        foreach (DrawOffer pendingOffer in pendingOffers)
        {
            pendingOffer.Expire(expiredAt);
        }
    }
}
