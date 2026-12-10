using System;
using Bastion.Domain.Matches.Boards;

namespace Bastion.Domain.Matches;

public class Participation
{
    public const byte FirstPlacement = 1;

    private static readonly PawnSymbol[] _pawnSymbolsInTurnOrder =
    [
        PawnSymbol.Blue,
        PawnSymbol.Red,
        PawnSymbol.Green,
        PawnSymbol.Yellow,
    ];

    internal Participation(MatchEntrant entrant, byte turnOrder, MatchFormat format)
    {
        AccountId = entrant.AccountId;
        TurnOrder = turnOrder;
        PawnSymbol = GetPawnSymbol(turnOrder);
        CurrentSquare = BoardLayout.GetStartingSquare(format.GameMode.BoardSize, turnOrder);
        RemainingWalls = format.WallsPerPlayer;
        var clockTime = TimeSpan.FromMinutes(format.ClockMinutes);
        double clockMilliseconds = clockTime.TotalMilliseconds;
        RemainingClockMilliseconds = (int)clockMilliseconds;
        InitialElo = entrant.EloRating;
        IsConnected = true;
    }

    private Participation()
    {
        CurrentSquare = string.Empty;
    }

    public int MatchId { get; private set; }

    public int AccountId { get; private set; }

    public byte TurnOrder { get; private set; }

    public PawnSymbol PawnSymbol { get; private set; }

    public string CurrentSquare { get; private set; }

    public byte RemainingWalls { get; private set; }

    public int? RemainingClockMilliseconds { get; private set; }

    public short? InitialElo { get; private set; }

    public short? FinalElo { get; private set; }

    public ParticipationResult? Result { get; private set; }

    public byte? Placement { get; private set; }

    public MatchEndReason? EndReason { get; private set; }

    public bool IsConnected { get; private set; }

    public DateTime? DisconnectedAt { get; private set; }

    public static PawnSymbol GetPawnSymbol(byte turnOrder)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(turnOrder, Match.FirstTurnOrder);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(turnOrder, _pawnSymbolsInTurnOrder.Length);

        int symbolIndex = turnOrder - Match.FirstTurnOrder;
        return _pawnSymbolsInTurnOrder[symbolIndex];
    }

    public bool HasWallsLeft()
    {
        return RemainingWalls > 0;
    }

    public bool HasEnded()
    {
        return Result is not null;
    }

    public bool HasEndedByDisconnection()
    {
        return EndReason == MatchEndReason.Disconnection;
    }

    public bool HasEloChange()
    {
        return InitialElo.HasValue && FinalElo.HasValue;
    }

    public bool HasStayedAway(DateTime now)
    {
        if (IsConnected || HasEnded() || DisconnectedAt is null)
        {
            return false;
        }

        TimeSpan timeAway = now - DisconnectedAt.Value;
        return timeAway >= MatchConnectionPolicy.ReturnDelay;
    }

    internal void Finish(ParticipationResult result)
    {
        if (HasEnded())
        {
            throw new InvalidOperationException("The participation has already ended.");
        }

        Result = result;
    }

    internal void Leave(MatchEndReason endReason, byte placement)
    {
        Finish(ParticipationResult.Lost);
        EndReason = endReason;
        Placement = placement;
    }

    internal void RecordDisconnection()
    {
        if (!HasEnded())
        {
            throw new InvalidOperationException("Only an ended participation records a disconnection.");
        }

        EndReason = MatchEndReason.Disconnection;
    }

    internal Participation CopyForPreview()
    {
        var copy = (Participation)MemberwiseClone();
        return copy;
    }

    internal void TakePlacement(byte placement)
    {
        ParticipationResult result = placement == FirstPlacement ? ParticipationResult.Won : ParticipationResult.Lost;
        Finish(result);
        Placement = placement;
    }

    internal void ReachGoal(byte placement)
    {
        TakePlacement(placement);
        EndReason = MatchEndReason.Goal;
    }

    internal void RecordFinalElo(short finalElo)
    {
        if (!HasEnded())
        {
            throw new InvalidOperationException("Only an ended participation gets a final elo.");
        }

        FinalElo = finalElo;
    }

    internal void MoveTo(string square)
    {
        CurrentSquare = square;
    }

    internal void SpendClock(int spentMilliseconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(spentMilliseconds);

        if (RemainingClockMilliseconds is null)
        {
            return;
        }

        int leftMilliseconds = RemainingClockMilliseconds.Value - spentMilliseconds;
        RemainingClockMilliseconds = Math.Max(leftMilliseconds, 0);
    }

    internal void RunOutOfClock()
    {
        RemainingClockMilliseconds = 0;
    }

    internal void Disconnect(DateTime disconnectedAt)
    {
        IsConnected = false;
        DisconnectedAt = disconnectedAt;
    }

    internal void Reconnect()
    {
        IsConnected = true;
    }

    internal void SpendWall()
    {
        if (!HasWallsLeft())
        {
            throw new InvalidOperationException("The player has no walls left.");
        }

        RemainingWalls--;
    }
}
