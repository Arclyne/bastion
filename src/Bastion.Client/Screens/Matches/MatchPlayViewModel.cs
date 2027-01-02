using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Networking.Matches.Connection;
using Bastion.Client.Networking.Matches.Moves;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.Matches.Walls;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Matches.Moves;
using Bastion.Domain.Matches.Walls;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.Matches;

public sealed class MatchPlayViewModel : ViewModel, IDisposable
{
    public const int MoveNotificationWaitSeconds = 5;
    private const int ClockTickMilliseconds = 250;
    private const short SingleMove = 1;
    private const int MaximumOutdatedAnswers = 3;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchPlayViewModel));
    private static readonly TimeSpan _moveNotificationWait = TimeSpan.FromSeconds(MoveNotificationWaitSeconds);
    private static readonly TimeSpan _clockTick = TimeSpan.FromMilliseconds(ClockTickMilliseconds);

    private readonly JoinedMatch _joinedMatch;
    private readonly IMatchClient _matches;
    private readonly TimeProvider _timeProvider;
    private readonly SynchronizationContext? _uiContext;
    private readonly Dictionary<byte, BoardCoordinates> _pawnsByTurnOrder;
    private readonly Dictionary<string, byte> _turnOrdersByNickname;
    private readonly Dictionary<byte, string> _nicknamesByTurnOrder;
    private readonly Dictionary<byte, byte> _remainingWallsByTurnOrder;
    private readonly Dictionary<byte, TimeSpan> _remainingClocksByTurnOrder;
    private readonly byte _boardSize;
    private readonly byte _ownTurnOrder;
    private readonly List<Wall> _walls = [];
    private readonly HashSet<byte> _departedTurnOrders = [];
    private readonly ITimer _moveNotificationTimer;
    private readonly ITimer _clockTimer;
    private List<BoardCoordinates> _reachableSquares = [];
    private bool _isWaitingForMoveNotification;
    private DateTimeOffset _turnStartedAt;
    private bool _areClocksStopped;
    private bool _isAwaitingState;
    private short _latestAnnouncedMoveNumber = Match.FirstMoveNumber;
    private int _outdatedAnswerCount;

    public MatchPlayViewModel(JoinedMatch joinedMatch, IMatchClient matches, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(joinedMatch);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _joinedMatch = joinedMatch;
        _matches = matches;
        _timeProvider = timeProvider;
        _uiContext = SynchronizationContext.Current;
        IReadOnlyList<FoundMatchParticipant> participants = joinedMatch.FoundMatch.Participants;
        _pawnsByTurnOrder = new Dictionary<byte, BoardCoordinates>(participants.Count);
        _turnOrdersByNickname = new Dictionary<string, byte>(participants.Count, StringComparer.Ordinal);
        _nicknamesByTurnOrder = new Dictionary<byte, string>(participants.Count);
        _remainingWallsByTurnOrder = new Dictionary<byte, byte>(participants.Count);
        _remainingClocksByTurnOrder = new Dictionary<byte, TimeSpan>(participants.Count);
        _boardSize = joinedMatch.GetBoardSize();
        _ownTurnOrder = joinedMatch.GetOwnTurnOrder();
        CurrentTurnOrder = Match.FirstTurnOrder;
        NextMoveNumber = Match.FirstMoveNumber;
        NoticeText = string.Empty;
        WinnerNickname = string.Empty;
        PlacePawnsAtStart(participants, joinedMatch.FoundMatch.Format);
        _turnStartedAt = timeProvider.GetUtcNow() + MatchClockPolicy.OpeningDelay;
        _clockTimer = timeProvider.CreateTimer(HandleClockTick, state: null, _clockTick, _clockTick);
        _moveNotificationTimer = timeProvider.CreateTimer(
            HandleMoveNotificationTimeout,
            state: null,
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan);
        _matches.PawnMoved += HandlePawnMoved;
        _matches.WallPlaced += HandleWallPlaced;
        _matches.ParticipationEnded += HandleParticipationEnded;
        _matches.MatchEnded += HandleMatchEnded;
    }

    public byte CurrentTurnOrder { get; private set; }

    public short NextMoveNumber { get; private set; }

    public bool IsMatchOver { get; private set; }

    public string WinnerNickname { get; private set; }

    public bool HasWinner => WinnerNickname.Length > 0;

    public MatchEndedEventArgs? FinalResult { get; private set; }

    public ParticipationEndedEventArgs? OwnDeparture { get; private set; }

    public bool IsSending { get; private set; }

    public bool IsOffline { get; private set; }

    public bool IsBusy => IsSending || _isAwaitingState;

    public BoardCoordinates? SelectedPawn { get; private set; }

    public IReadOnlyList<BoardCoordinates> ReachableSquares => _reachableSquares;

    public BoardCoordinates? VacatedSquare { get; private set; }

    public Wall? NewestWall { get; private set; }

    public IReadOnlyDictionary<byte, BoardCoordinates> Pawns => _pawnsByTurnOrder;

    public IReadOnlyList<Wall> Walls => _walls;

    public string NoticeText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(NoticeText))]
    public bool HasNotice => NoticeText.Length > 0;

    public event EventHandler? StateChanged;

    public event EventHandler? ClockTicked;

    public event EventHandler<ParticipationEndedEventArgs>? OwnParticipationEnded;

    public event EventHandler<MatchEndedEventArgs>? MatchEnded;

    public event EventHandler<MatchRejoinedEventArgs>? Rejoined;

    public event EventHandler? SessionEnded;

    public event EventHandler? StateRequested;

    public event EventHandler? ConnectionDoubted;

    public async Task SelectSquare(BoardCoordinates square)
    {
        ArgumentNullException.ThrowIfNull(square);

        if (!CanChooseMove())
        {
            return;
        }

        ClearNotice();
        if (SelectedPawn is null)
        {
            SelectOwnPawn(square);
            return;
        }

        if (square == SelectedPawn)
        {
            ClearSelection();
            return;
        }

        if (!_reachableSquares.Contains(square))
        {
            NoticeText = Strings.MatchMoveNotAllowed;
            return;
        }

        await MovePawn(square);
    }

    public void ClearSelection()
    {
        if (SelectedPawn is null)
        {
            return;
        }

        SelectedPawn = null;
        _reachableSquares = [];
        OnStateChanged();
    }

    public void ClearNotice()
    {
        NoticeText = string.Empty;
    }

    public Board BuildBoard()
    {
        return new Board(_boardSize, _pawnsByTurnOrder, _walls);
    }

    public byte GetRemainingWalls(byte turnOrder)
    {
        return _remainingWallsByTurnOrder.GetValueOrDefault(turnOrder);
    }

    public TimeSpan GetRemainingClock(byte turnOrder)
    {
        TimeSpan remainingClock = _remainingClocksByTurnOrder.GetValueOrDefault(turnOrder);
        if (_areClocksStopped || turnOrder != CurrentTurnOrder)
        {
            return remainingClock;
        }

        TimeSpan turnTime = _timeProvider.GetUtcNow() - _turnStartedAt;
        if (turnTime <= TimeSpan.Zero)
        {
            return remainingClock;
        }

        TimeSpan clockLeft = remainingClock - turnTime;
        if (clockLeft <= TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        return clockLeft;
    }

    public string DescribeWallRejection(WallRejectionReason reason, byte? blockedTurnOrder)
    {
        string blockedNickname = blockedTurnOrder is not null ? FindNickname(blockedTurnOrder.Value) : string.Empty;
        return WallRejectionText.Describe(reason, blockedNickname);
    }

    public bool IsWallTurn()
    {
        byte ownRemainingWalls = GetRemainingWalls(_ownTurnOrder);
        return !IsMatchOver && IsOwnTurn() && ownRemainingWalls > 0;
    }

    public bool CanPlaceWall()
    {
        return !IsBusy && !IsOffline && IsWallTurn();
    }

    public async Task PlaceWall(Wall wall)
    {
        ArgumentNullException.ThrowIfNull(wall);

        if (!CanPlaceWall())
        {
            return;
        }

        ClearNotice();
        string groove = BoardLayout.ToSquare(wall.Groove);
        var orientation = MatchWallTranslator.ToPlacedWallOrientation(wall.Orientation);
        var chosenWall = new ChosenWall
        {
            MatchId = _joinedMatch.FoundMatch.MatchId,
            MoveNumber = NextMoveNumber,
            Groove = groove,
            Orientation = orientation,
        };
        Action placeWall = () => PlaceInJoinedMatch(chosenWall);
        bool isSubmitted = await TrySubmitTurn(placeWall);
        if (isSubmitted)
        {
            WaitForMoveNotification(chosenWall.MoveNumber);
        }
    }

    public void GoOffline()
    {
        IsOffline = true;
        ClearSelection();
        OnStateChanged();
    }

    public void ApplyRejoinedMatch(RejoinedMatch rejoinedMatch)
    {
        ArgumentNullException.ThrowIfNull(rejoinedMatch);

        StopWaitingForMoveNotification();
        IsOffline = false;
        _isAwaitingState = false;
        if (IsOutdated(rejoinedMatch) && _outdatedAnswerCount < MaximumOutdatedAnswers)
        {
            _outdatedAnswerCount++;
            _logger.Warn(
                "The state of the match is older than the board; it is asked for again. "
                + $"ReceivedNumber={rejoinedMatch.NextMoveNumber}; AnnouncedNumber={_latestAnnouncedMoveNumber}");
            RequestState();
            return;
        }

        _outdatedAnswerCount = 0;
        RebuildBoard(rejoinedMatch);
        Rejoined?.Invoke(this, new MatchRejoinedEventArgs(rejoinedMatch));
        FinishRejoin(rejoinedMatch);
    }

    public void RequestState()
    {
        if (IsMatchOver || IsOffline || _isAwaitingState)
        {
            return;
        }

        _isAwaitingState = true;
        ClearSelection();
        OnStateChanged();
        StateRequested?.Invoke(this, EventArgs.Empty);
    }

    public void EndSession()
    {
        SessionEnded?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        StopClocks();
        StopWaitingForMoveNotification();
        _clockTimer.Dispose();
        _moveNotificationTimer.Dispose();
        _matches.PawnMoved -= HandlePawnMoved;
        _matches.WallPlaced -= HandleWallPlaced;
        _matches.ParticipationEnded -= HandleParticipationEnded;
        _matches.MatchEnded -= HandleMatchEnded;
    }

    private bool IsOutdated(RejoinedMatch rejoinedMatch)
    {
        if (rejoinedMatch.Ending is not null || rejoinedMatch.OwnDeparture is not null)
        {
            return false;
        }

        return rejoinedMatch.NextMoveNumber < _latestAnnouncedMoveNumber
            || rejoinedMatch.Players.Any(HasLeftTheBoard);
    }

    private bool HasLeftTheBoard(RejoinedPlayer player)
    {
        return !player.HasEnded && _departedTurnOrders.Contains(player.TurnOrder);
    }

    private void RebuildBoard(RejoinedMatch rejoinedMatch)
    {
        _pawnsByTurnOrder.Clear();
        _walls.Clear();
        _departedTurnOrders.Clear();
        foreach (RejoinedPlayer player in rejoinedMatch.Players)
        {
            PlaceRejoinedPlayer(player);
        }

        IEnumerable<RejoinedMove> wallMoves = rejoinedMatch.Moves.Where(playedMove => playedMove.IsWall);
        foreach (RejoinedMove wallMove in wallMoves)
        {
            AddRejoinedWall(wallMove);
        }

        VacatedSquare = null;
        NewestWall = rejoinedMatch.Moves.LastOrDefault() is { IsWall: true } ? _walls.LastOrDefault() : null;
        CurrentTurnOrder = rejoinedMatch.CurrentTurnOrder;
        _turnStartedAt = _timeProvider.GetUtcNow() - rejoinedMatch.TurnElapsed;
        SelectedPawn = null;
        _reachableSquares = [];
        _latestAnnouncedMoveNumber = rejoinedMatch.NextMoveNumber;
        ReachMoveNumber(rejoinedMatch.NextMoveNumber);
    }

    private void ReachMoveNumber(short nextMoveNumber)
    {
        if (nextMoveNumber > NextMoveNumber)
        {
            ClearNotice();
        }

        NextMoveNumber = nextMoveNumber;
        _latestAnnouncedMoveNumber = Math.Max(_latestAnnouncedMoveNumber, nextMoveNumber);
    }

    private void PlacePawnsAtStart(IReadOnlyList<FoundMatchParticipant> participants, FoundMatchFormat format)
    {
        var startingClock = TimeSpan.FromMinutes(format.ClockMinutes);
        foreach (FoundMatchParticipant participant in participants)
        {
            BoardCoordinates start = BoardLayout.GetStartingCoordinates(_boardSize, participant.TurnOrder);
            _pawnsByTurnOrder[participant.TurnOrder] = start;
            _turnOrdersByNickname[participant.Nickname] = participant.TurnOrder;
            _nicknamesByTurnOrder[participant.TurnOrder] = participant.Nickname;
            _remainingWallsByTurnOrder[participant.TurnOrder] = format.WallsPerPlayer;
            _remainingClocksByTurnOrder[participant.TurnOrder] = startingClock;
        }
    }

    private void PlaceRejoinedPlayer(RejoinedPlayer player)
    {
        _remainingWallsByTurnOrder[player.TurnOrder] = player.RemainingWalls;
        _remainingClocksByTurnOrder[player.TurnOrder] = player.RemainingClock;
        BoardCoordinates square = BoardLayout.FindSquare(player.Square);
        if (player.HasEnded)
        {
            _departedTurnOrders.Add(player.TurnOrder);
            return;
        }

        if (square == BoardLayout.OffBoardSquare)
        {
            return;
        }

        _pawnsByTurnOrder[player.TurnOrder] = square;
    }

    private void AddRejoinedWall(RejoinedMove wallMove)
    {
        BoardCoordinates groove = BoardLayout.FindSquare(wallMove.Groove);
        if (groove == BoardLayout.OffBoardSquare)
        {
            _logger.Warn($"A wall of the rejoined match has a groove the board cannot place. Groove={wallMove.Groove}");
            return;
        }

        var orientation = MatchWallTranslator.ToWallOrientation(wallMove.Orientation);
        var wall = new Wall(groove, orientation);
        _walls.Add(wall);
    }

    private void FinishRejoin(RejoinedMatch rejoinedMatch)
    {
        if (rejoinedMatch.Ending is not null)
        {
            ApplyMatchEnd(rejoinedMatch.Ending);
            return;
        }

        if (rejoinedMatch.OwnDeparture is not null)
        {
            ApplyParticipationEnd(rejoinedMatch.OwnDeparture);
            return;
        }

        OnStateChanged();
    }

    private void HandleClockTick(object? state)
    {
        UiThread.Run(_uiContext, OnClockTicked);
    }

    private void OnClockTicked()
    {
        ClockTicked?.Invoke(this, EventArgs.Empty);
    }

    private void HandlePawnMoved(object? sender, PawnMovedEventArgs e)
    {
        if (!_joinedMatch.IsJoinedMatch(e.MatchId))
        {
            return;
        }

        Action applyPawnMove = () => ApplyPawnMove(e);
        UiThread.Run(_uiContext, applyPawnMove);
    }

    private void ApplyPawnMove(PawnMovedEventArgs pawnMove)
    {
        if (!IsNextMove(pawnMove.NextMoveNumber))
        {
            CatchUpWith(pawnMove.NextMoveNumber);
            return;
        }

        BoardCoordinates destination = BoardLayout.FindSquare(pawnMove.ToSquare);
        bool isKnownMover = _turnOrdersByNickname.TryGetValue(pawnMove.MoverNickname, out byte moverTurnOrder);
        if (!isKnownMover || destination == BoardLayout.OffBoardSquare)
        {
            _logger.Warn(
                $"A pawn move arrived that the board cannot place. MatchId={pawnMove.MatchId}; Square={pawnMove.ToSquare}; "
                + $"IsKnownMover={isKnownMover}");
            return;
        }

        VacatedSquare = _pawnsByTurnOrder.GetValueOrDefault(moverTurnOrder);
        NewestWall = null;
        _pawnsByTurnOrder[moverTurnOrder] = destination;
        AdvanceTurn(pawnMove.NextTurnOrder, pawnMove.NextMoveNumber);
        SettleClock(moverTurnOrder, pawnMove.RemainingClockMilliseconds);
        ClearSelection();
        OnStateChanged();
    }

    private bool IsNextMove(short nextMoveNumber)
    {
        return nextMoveNumber == NextMoveNumber + SingleMove;
    }

    private void CatchUpWith(short announcedMoveNumber)
    {
        if (announcedMoveNumber <= NextMoveNumber)
        {
            return;
        }

        _logger.Warn(
            "A move was announced before an earlier one; the state of the match is asked for. "
            + $"NextMoveNumber={NextMoveNumber}; AnnouncedNumber={announcedMoveNumber}");
        _latestAnnouncedMoveNumber = Math.Max(_latestAnnouncedMoveNumber, announcedMoveNumber);
        RequestState();
    }

    private void AdvanceTurn(byte turnOrder, short nextMoveNumber)
    {
        bool hasTurnPassed = turnOrder != CurrentTurnOrder || nextMoveNumber > NextMoveNumber;
        bool isOwnTurnSkipped = hasTurnPassed && IsOwnTurnSkipped(turnOrder);
        if (hasTurnPassed)
        {
            StartTurnClock();
        }

        CurrentTurnOrder = turnOrder;
        ReachMoveNumber(nextMoveNumber);
        StopWaitingForMoveNotification();
        if (isOwnTurnSkipped)
        {
            NoticeText = Strings.MatchTurnSkipped;
        }
    }

    private bool IsOwnTurnSkipped(byte nextTurnOrder)
    {
        return _pawnsByTurnOrder.ContainsKey(_ownTurnOrder)
            && CountTurnsUntil(_ownTurnOrder) < CountTurnsUntil(nextTurnOrder);
    }

    private int CountTurnsUntil(byte turnOrder)
    {
        int playerCount = _joinedMatch.FoundMatch.Participants.Count;
        int turnCount = (turnOrder - CurrentTurnOrder + playerCount) % playerCount;
        return turnCount == 0 ? playerCount : turnCount;
    }

    private void StartTurnClock()
    {
        _remainingClocksByTurnOrder[CurrentTurnOrder] = GetRemainingClock(CurrentTurnOrder);
        DateTimeOffset now = _timeProvider.GetUtcNow();
        if (now > _turnStartedAt)
        {
            _turnStartedAt = now;
        }
    }

    private void StopWaitingForMoveNotification()
    {
        if (!_isWaitingForMoveNotification)
        {
            return;
        }

        _isWaitingForMoveNotification = false;
        _moveNotificationTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        IsSending = false;
    }

    private void SettleClock(byte turnOrder, int? remainingClockMilliseconds)
    {
        if (remainingClockMilliseconds is null)
        {
            return;
        }

        _remainingClocksByTurnOrder[turnOrder] = TimeSpan.FromMilliseconds(remainingClockMilliseconds.Value);
    }

    private void EndMatch(string winnerNickname)
    {
        StopClocks();
        IsMatchOver = true;
        WinnerNickname = winnerNickname;
        ClearSelection();
        OnStateChanged();
    }

    private void StopClocks()
    {
        if (!_areClocksStopped)
        {
            _remainingClocksByTurnOrder[CurrentTurnOrder] = GetRemainingClock(CurrentTurnOrder);
            _areClocksStopped = true;
        }

        _clockTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    private void OnStateChanged()
    {
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void HandleWallPlaced(object? sender, WallPlacedEventArgs e)
    {
        if (!_joinedMatch.IsJoinedMatch(e.MatchId))
        {
            return;
        }

        Action applyWallPlacement = () => ApplyWallPlacement(e);
        UiThread.Run(_uiContext, applyWallPlacement);
    }

    private void ApplyWallPlacement(WallPlacedEventArgs wallPlacement)
    {
        if (!IsNextMove(wallPlacement.NextMoveNumber))
        {
            CatchUpWith(wallPlacement.NextMoveNumber);
            return;
        }

        BoardCoordinates groove = BoardLayout.FindSquare(wallPlacement.Groove);
        bool isKnownPlacer = _turnOrdersByNickname.TryGetValue(wallPlacement.PlacerNickname, out byte placerTurnOrder);
        if (!isKnownPlacer || groove == BoardLayout.OffBoardSquare)
        {
            _logger.Warn(
                $"A wall arrived that the board cannot place. MatchId={wallPlacement.MatchId}; Groove={wallPlacement.Groove}; "
                + $"IsKnownPlacer={isKnownPlacer}");
            return;
        }

        var orientation = MatchWallTranslator.ToWallOrientation(wallPlacement.Orientation);
        var wall = new Wall(groove, orientation);
        _walls.Add(wall);
        VacatedSquare = null;
        NewestWall = wall;
        _remainingWallsByTurnOrder[placerTurnOrder] = wallPlacement.RemainingWalls;
        AdvanceTurn(wallPlacement.NextTurnOrder, wallPlacement.NextMoveNumber);
        SettleClock(placerTurnOrder, wallPlacement.RemainingClockMilliseconds);
        ClearSelection();
        OnStateChanged();
    }

    private void HandleParticipationEnded(object? sender, ParticipationEndedEventArgs e)
    {
        if (!_joinedMatch.IsJoinedMatch(e.MatchId))
        {
            return;
        }

        Action applyParticipationEnd = () => ApplyParticipationEnd(e);
        UiThread.Run(_uiContext, applyParticipationEnd);
    }

    private void ApplyParticipationEnd(ParticipationEndedEventArgs participationEnd)
    {
        _pawnsByTurnOrder.Remove(participationEnd.DepartingTurnOrder);
        bool isNewDeparture = _departedTurnOrders.Add(participationEnd.DepartingTurnOrder);
        if (isNewDeparture && participationEnd.NextMoveNumber == NextMoveNumber)
        {
            AdvanceTurn(participationEnd.NextTurnOrder, participationEnd.NextMoveNumber);
        }

        ClearSelection();
        if (participationEnd.DepartingTurnOrder == _ownTurnOrder)
        {
            StopClocks();
            IsMatchOver = true;
            OwnDeparture = participationEnd;
            OwnParticipationEnded?.Invoke(this, participationEnd);
        }

        OnStateChanged();
        CatchUpWith(participationEnd.NextMoveNumber);
    }

    private void HandleMatchEnded(object? sender, MatchEndedEventArgs e)
    {
        if (!_joinedMatch.IsJoinedMatch(e.MatchId))
        {
            return;
        }

        Action applyMatchEnd = () => ApplyMatchEnd(e);
        UiThread.Run(_uiContext, applyMatchEnd);
    }

    private void ApplyMatchEnd(MatchEndedEventArgs matchEnd)
    {
        if (FinalResult is not null)
        {
            return;
        }

        string winnerNickname = FindWinnerNickname(matchEnd.Standings);
        EndMatch(winnerNickname);
        FinalResult = matchEnd;
        MatchEnded?.Invoke(this, matchEnd);
    }

    private string FindWinnerNickname(IReadOnlyList<PlayerStanding> standings)
    {
        PlayerStanding? winner = standings.FirstOrDefault(standing => standing.Result == StandingResult.Won);
        if (winner is null)
        {
            return string.Empty;
        }

        return FindNickname(winner.TurnOrder);
    }

    private bool CanChooseMove()
    {
        return !IsMatchOver && !IsBusy && !IsOffline;
    }

    private void SelectOwnPawn(BoardCoordinates square)
    {
        BoardCoordinates ownPawn = _pawnsByTurnOrder[_ownTurnOrder];
        if (!IsOwnTurn() || square != ownPawn)
        {
            return;
        }

        Board board = BuildBoard();
        IReadOnlyList<BoardCoordinates> reachableSquares = PawnMovePolicy.ListReachableSquares(board, _ownTurnOrder);
        _reachableSquares = [.. reachableSquares];
        SelectedPawn = ownPawn;
        ShowBlockedPawn();
        OnStateChanged();
    }

    private void ShowBlockedPawn()
    {
        if (_reachableSquares.Count == 0 && IsWallTurn())
        {
            NoticeText = Strings.MatchPawnBlocked;
        }
    }

    private bool IsOwnTurn()
    {
        return CurrentTurnOrder == _ownTurnOrder;
    }

    private async Task MovePawn(BoardCoordinates destination)
    {
        string toSquare = BoardLayout.ToSquare(destination);
        var chosenMove = new ChosenPawnMove(_joinedMatch.FoundMatch.MatchId, NextMoveNumber, toSquare);
        Action moveInJoinedMatch = () => MoveInJoinedMatch(chosenMove);
        bool isSubmitted = await TrySubmitTurn(moveInJoinedMatch);
        if (isSubmitted)
        {
            ClearSelection();
            WaitForMoveNotification(chosenMove.MoveNumber);
        }
    }

    private void MoveInJoinedMatch(ChosenPawnMove chosenMove)
    {
        _matches.MovePawn(_joinedMatch.Session.Token, chosenMove);
    }

    private async Task<bool> TrySubmitTurn(Action turnSubmission)
    {
        short sentMoveNumber = NextMoveNumber;
        ShowSending(isSending: true);
        try
        {
            await Task.Run(turnSubmission);
            return true;
        }
        catch (NotYourTurnException ex)
        {
            _logger.Warn($"The server says it is not this player's move. NextMoveNumber={ex.NextMoveNumber}", ex);
            RequestState();
        }
        catch (IllegalMoveException ex)
        {
            _logger.Warn("The server turned down a pawn move.", ex);
            NoticeText = Strings.MatchMoveNotAllowed;
            RequestState();
        }
        catch (IllegalWallException ex)
        {
            _logger.Warn($"The server turned down a wall. Rejection={ex.Rejection}", ex);
            ShowWallRejection(ex.Rejection, ex.BlockedTurnOrder);
            RequestState();
        }
        catch (MatchNotJoinedException ex)
        {
            _logger.Warn("The server says the player is not in that match.", ex);
            RequestState();
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The move could not be sent because the session is no longer valid.", ex);
            EndSession();
        }
        catch (ServerUnreachableException ex)
        {
            ReportMoveFailure(ex, sentMoveNumber);
        }
        catch (ConnectionLostException ex)
        {
            ReportMoveFailure(ex, sentMoveNumber);
        }
        catch (ServerErrorException ex)
        {
            ReportMoveFailure(ex, sentMoveNumber);
            RequestState();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The move could not be sent because the connection is closed.", ex);
        }
        finally
        {
            ShowSending(isSending: false);
        }

        return false;
    }

    private void ShowSending(bool isSending)
    {
        IsSending = isSending;
        OnStateChanged();
    }

    private void ShowWallRejection(WallPlacementRejection rejection, byte? blockedTurnOrder)
    {
        WallRejectionReason reason = MatchWallTranslator.ToRejectionReason(rejection);
        NoticeText = DescribeWallRejection(reason, blockedTurnOrder);
    }

    private void ReportMoveFailure(Exception cause, short sentMoveNumber)
    {
        if (HasBeenPlayed(sentMoveNumber))
        {
            _logger.Warn($"The move was played, but its answer was lost. MoveNumber={sentMoveNumber}", cause);
            return;
        }

        _logger.Error("The move could not be sent.", cause);
        NoticeText = Strings.MatchMoveFailed;
    }

    private bool HasBeenPlayed(short sentMoveNumber)
    {
        return NextMoveNumber > sentMoveNumber;
    }

    private void WaitForMoveNotification(short sentMoveNumber)
    {
        if (HasBeenPlayed(sentMoveNumber))
        {
            return;
        }

        _isWaitingForMoveNotification = true;
        _moveNotificationTimer.Change(_moveNotificationWait, Timeout.InfiniteTimeSpan);
        ShowSending(isSending: true);
    }

    private void HandleMoveNotificationTimeout(object? state)
    {
        UiThread.Run(_uiContext, StopWaitingAfterTimeout);
    }

    private void StopWaitingAfterTimeout()
    {
        if (!_isWaitingForMoveNotification)
        {
            return;
        }

        _logger.Warn($"The own move did not come back from the server in time. NextMoveNumber={NextMoveNumber}");
        StopWaitingForMoveNotification();
        OnStateChanged();
        ConnectionDoubted?.Invoke(this, EventArgs.Empty);
    }

    private string FindNickname(byte turnOrder)
    {
        return _nicknamesByTurnOrder.GetValueOrDefault(turnOrder, string.Empty);
    }

    private void PlaceInJoinedMatch(ChosenWall wall)
    {
        _matches.PlaceWall(_joinedMatch.Session.Token, wall);
    }
}
