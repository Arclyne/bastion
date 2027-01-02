using System;
using Bastion.Client.Networking.Matches.Connection;
using Bastion.Client.Networking.Matches.Moves;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Contracts.Matches;
using Bastion.Contracts.Notifications.Matches;
using Xunit;
using TurnStateSummary = (
    byte CurrentTurnOrder,
    short NextMoveNumber,
    System.TimeSpan TurnElapsed,
    byte PendingDrawOffererTurnOrder,
    int DrawMovesLeft);

namespace Bastion.Client.Tests.Matches;

public sealed class TestMatchSnapshotTranslator
{
    private const int MatchId = 42;
    private const byte BoardSize = 9;
    private const byte WallsPerPlayer = 10;
    private const byte ClockMinutes = 5;
    private const string Nickname = "marta_muros";
    private const short EloRating = 1500;
    private const byte FirstTurn = 1;
    private const byte SecondTurn = 2;
    private const string PlayerSquare = "e9";
    private const byte RemainingWalls = 7;
    private const int RemainingClockMilliseconds = 90000;
    private const int DisconnectedMilliseconds = 4000;
    private const short ThirdMoveNumber = 3;
    private const string WallGroove = "d5";
    private const int TurnElapsedMilliseconds = 1200;
    private const int DrawMovesLeft = 6;
    private const WallOrientation UnknownOrientation = (WallOrientation)99;

    [Fact]
    public void ToOngoingMatch_NotFound_ReturnsNone()
    {
        var ongoingMatch = new OngoingMatch { IsFound = false, Snapshot = CreateSnapshot() };

        FoundOngoingMatch foundMatch = MatchSnapshotTranslator.ToOngoingMatch(ongoingMatch);

        Assert.Equal(FoundOngoingMatch.None, foundMatch);
    }

    [Fact]
    public void ToOngoingMatch_FoundWithoutSnapshot_ReturnsNone()
    {
        var ongoingMatch = new OngoingMatch { IsFound = true };

        FoundOngoingMatch foundMatch = MatchSnapshotTranslator.ToOngoingMatch(ongoingMatch);

        Assert.Equal(FoundOngoingMatch.None, foundMatch);
    }

    [Fact]
    public void ToOngoingMatch_Found_KeepsTheMatch()
    {
        var ongoingMatch = new OngoingMatch { IsFound = true, Snapshot = CreateSnapshot() };

        FoundOngoingMatch foundMatch = MatchSnapshotTranslator.ToOngoingMatch(ongoingMatch);

        Assert.Equal(MatchId, foundMatch.Match?.FoundMatch.MatchId);
    }

    [Fact]
    public void ToRejoinedMatch_AnySnapshot_KeepsTheFormat()
    {
        var expectedFormat = new FoundMatchFormat(BoardSize, WallsPerPlayer, ClockMinutes);

        var rejoinedMatch = MatchSnapshotTranslator.ToRejoinedMatch(CreateSnapshot());

        Assert.Equal(expectedFormat, rejoinedMatch.FoundMatch.Format);
    }

    [Fact]
    public void ToRejoinedMatch_SnapshotPlayer_KeepsTheParticipant()
    {
        var expectedParticipant = new FoundMatchParticipant(Nickname, EloRating, FirstTurn);

        var rejoinedMatch = MatchSnapshotTranslator.ToRejoinedMatch(CreateSnapshot());

        Assert.Equal(expectedParticipant, rejoinedMatch.FoundMatch.Participants[0]);
    }

    [Fact]
    public void ToRejoinedMatch_NamelessPlayer_UsesEmptyNickname()
    {
        var snapshot = new MatchSnapshot { Players = [new SnapshotPlayer()] };

        var rejoinedMatch = MatchSnapshotTranslator.ToRejoinedMatch(snapshot);

        Assert.Equal(string.Empty, rejoinedMatch.FoundMatch.Participants[0].Nickname);
    }

    [Fact]
    public void ToRejoinedMatch_SnapshotPlayer_KeepsThePlayer()
    {
        var expectedPlayer = new RejoinedPlayer
        {
            TurnOrder = FirstTurn,
            Square = PlayerSquare,
            RemainingWalls = RemainingWalls,
            RemainingClock = TimeSpan.FromMilliseconds(RemainingClockMilliseconds),
            HasEnded = true,
            IsConnected = true,
            TimeAway = TimeSpan.FromMilliseconds(DisconnectedMilliseconds),
        };

        var rejoinedMatch = MatchSnapshotTranslator.ToRejoinedMatch(CreateSnapshot());

        Assert.Equal(expectedPlayer, rejoinedMatch.Players[0]);
    }

    [Fact]
    public void ToRejoinedMatch_PlayerWithoutSquare_UsesEmptySquare()
    {
        var snapshot = new MatchSnapshot { Players = [new SnapshotPlayer()] };

        var rejoinedMatch = MatchSnapshotTranslator.ToRejoinedMatch(snapshot);

        Assert.Equal(string.Empty, rejoinedMatch.Players[0].Square);
    }

    [Fact]
    public void ToRejoinedMatch_PlayerWithoutClock_HasNoRemainingClock()
    {
        var snapshot = new MatchSnapshot { Players = [new SnapshotPlayer()] };

        var rejoinedMatch = MatchSnapshotTranslator.ToRejoinedMatch(snapshot);

        Assert.Equal(TimeSpan.Zero, rejoinedMatch.Players[0].RemainingClock);
    }

    [Fact]
    public void ToRejoinedMatch_SnapshotMove_KeepsTheMove()
    {
        var expectedMove = new RejoinedMove
        {
            MoveNumber = ThirdMoveNumber,
            TurnOrder = SecondTurn,
            IsWall = true,
            Groove = WallGroove,
            Orientation = PlacedWallOrientation.Vertical,
        };

        var rejoinedMatch = MatchSnapshotTranslator.ToRejoinedMatch(CreateSnapshot());

        Assert.Equal(expectedMove, rejoinedMatch.Moves[0]);
    }

    [Fact]
    public void ToRejoinedMatch_MoveWithoutGroove_UsesEmptyGroove()
    {
        var snapshot = new MatchSnapshot { Moves = [new SnapshotMove()] };

        var rejoinedMatch = MatchSnapshotTranslator.ToRejoinedMatch(snapshot);

        Assert.Equal(string.Empty, rejoinedMatch.Moves[0].Groove);
    }

    [Theory]
    [InlineData(WallOrientation.Horizontal, PlacedWallOrientation.Horizontal)]
    [InlineData(WallOrientation.Vertical, PlacedWallOrientation.Vertical)]
    public void ToRejoinedMatch_AnyOrientation_KeepsSameOrientation(
        WallOrientation orientation,
        PlacedWallOrientation expected)
    {
        var snapshot = new MatchSnapshot { Moves = [new SnapshotMove { Orientation = orientation }] };

        var rejoinedMatch = MatchSnapshotTranslator.ToRejoinedMatch(snapshot);

        Assert.Equal(expected, rejoinedMatch.Moves[0].Orientation);
    }

    [Fact]
    public void ToRejoinedMatch_UnknownOrientation_ThrowsArgumentOutOfRangeException()
    {
        var snapshot = new MatchSnapshot { Moves = [new SnapshotMove { Orientation = UnknownOrientation }] };

        Action translate = () => MatchSnapshotTranslator.ToRejoinedMatch(snapshot);

        Assert.Throws<ArgumentOutOfRangeException>(translate);
    }

    [Fact]
    public void ToRejoinedMatch_EmptySnapshot_HasNoPlayers()
    {
        var rejoinedMatch = MatchSnapshotTranslator.ToRejoinedMatch(new MatchSnapshot());

        Assert.Empty(rejoinedMatch.Players);
    }

    [Fact]
    public void ToRejoinedMatch_EmptySnapshot_HasNoMoves()
    {
        var rejoinedMatch = MatchSnapshotTranslator.ToRejoinedMatch(new MatchSnapshot());

        Assert.Empty(rejoinedMatch.Moves);
    }

    [Fact]
    public void ToRejoinedMatch_AnySnapshot_KeepsTheTurnState()
    {
        TurnStateSummary expectedTurnState = (
            SecondTurn,
            ThirdMoveNumber,
            TimeSpan.FromMilliseconds(TurnElapsedMilliseconds),
            FirstTurn,
            DrawMovesLeft);

        var rejoinedMatch = MatchSnapshotTranslator.ToRejoinedMatch(CreateSnapshot());

        Assert.Equal(expectedTurnState, SummarizeTurnState(rejoinedMatch));
    }

    [Fact]
    public void ToRejoinedMatch_EndedSnapshot_KeepsTheEnding()
    {
        MatchSnapshot snapshot = CreateSnapshot();
        snapshot.Ending = new MatchEndedNotification { MatchId = MatchId, DecidingTurnOrder = SecondTurn };

        var rejoinedMatch = MatchSnapshotTranslator.ToRejoinedMatch(snapshot);

        Assert.Equal(SecondTurn, rejoinedMatch.Ending?.DecidingTurnOrder);
    }

    [Fact]
    public void ToRejoinedMatch_OngoingSnapshot_HasNoEnding()
    {
        var rejoinedMatch = MatchSnapshotTranslator.ToRejoinedMatch(CreateSnapshot());

        Assert.Null(rejoinedMatch.Ending);
    }

    [Fact]
    public void ToRejoinedMatch_DepartedPlayer_KeepsTheDeparture()
    {
        MatchSnapshot snapshot = CreateSnapshot();
        snapshot.OwnDeparture = new ParticipationEndedNotification { MatchId = MatchId, DepartingTurnOrder = SecondTurn };

        var rejoinedMatch = MatchSnapshotTranslator.ToRejoinedMatch(snapshot);

        Assert.Equal(SecondTurn, rejoinedMatch.OwnDeparture?.DepartingTurnOrder);
    }

    [Fact]
    public void ToRejoinedMatch_PresentPlayer_HasNoDeparture()
    {
        var rejoinedMatch = MatchSnapshotTranslator.ToRejoinedMatch(CreateSnapshot());

        Assert.Null(rejoinedMatch.OwnDeparture);
    }

    private static MatchSnapshot CreateSnapshot()
    {
        var player = new SnapshotPlayer
        {
            TurnOrder = FirstTurn,
            Nickname = Nickname,
            EloRating = EloRating,
            Square = PlayerSquare,
            RemainingWalls = RemainingWalls,
            RemainingClockMilliseconds = RemainingClockMilliseconds,
            HasEnded = true,
            IsConnected = true,
            DisconnectedMilliseconds = DisconnectedMilliseconds,
        };
        var move = new SnapshotMove
        {
            MoveNumber = ThirdMoveNumber,
            TurnOrder = SecondTurn,
            IsWall = true,
            Groove = WallGroove,
            Orientation = WallOrientation.Vertical,
        };
        var snapshot = new MatchSnapshot
        {
            MatchId = MatchId,
            BoardSize = BoardSize,
            WallsPerPlayer = WallsPerPlayer,
            ClockMinutes = ClockMinutes,
            Players = [player],
            Moves = [move],
            CurrentTurnOrder = SecondTurn,
            NextMoveNumber = ThirdMoveNumber,
            TurnElapsedMilliseconds = TurnElapsedMilliseconds,
            PendingDrawOffererTurnOrder = FirstTurn,
            DrawMovesLeft = DrawMovesLeft,
        };
        return snapshot;
    }

    private static TurnStateSummary SummarizeTurnState(RejoinedMatch rejoinedMatch)
    {
        return (
            rejoinedMatch.CurrentTurnOrder,
            rejoinedMatch.NextMoveNumber,
            rejoinedMatch.TurnElapsed,
            rejoinedMatch.PendingDrawOffererTurnOrder,
            rejoinedMatch.DrawMovesLeft);
    }
}
