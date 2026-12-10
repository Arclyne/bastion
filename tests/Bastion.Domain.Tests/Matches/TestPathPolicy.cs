using System;
using System.Collections.Generic;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Matches.Walls;
using Bastion.Domain.Tests.GameModes;
using Xunit;

namespace Bastion.Domain.Tests.Matches;

public sealed class TestPathPolicy
{
    private const byte TurnOrderWithoutPawn = 5;
    private const int FirstIndex = 0;
    private const int SecondIndex = 1;
    private const int CenterIndex = 4;
    private const int BeforeLastIndex = 7;
    private const int LastIndex = 8;
    private const int QuickStartDistance = 6;
    private const int ClassicStartDistance = 8;
    private const int DetourDistance = 9;
    private const int OnGoalDistance = 0;
    private const int OneStepDistance = 1;
    private const string BoardParameterName = "board";

    private static readonly BoardCoordinates _firstStart = new(CenterIndex, FirstIndex);
    private static readonly BoardCoordinates _secondStart = new(CenterIndex, LastIndex);
    private static readonly BoardCoordinates _inFrontOfFirstStart = new(CenterIndex, SecondIndex);
    private static readonly BoardCoordinates _corner = new(FirstIndex, FirstIndex);
    private static readonly BoardCoordinates _firstColumnGoal = new(FirstIndex, LastIndex);
    private static readonly BoardCoordinates _secondColumnGroove = new(SecondIndex, FirstIndex);

    private static readonly Wall _wallInFrontOfFirstStart = new(_firstStart, WallOrientation.Horizontal);
    private static readonly Wall _cornerRoof = new(_corner, WallOrientation.Horizontal);
    private static readonly Wall _cornerSide = new(_secondColumnGroove, WallOrientation.Vertical);

    [Theory]
    [InlineData(GameModeSampleFactory.QuickBoardSize, Match.FirstTurnOrder, QuickStartDistance)]
    [InlineData(GameModeSampleFactory.QuickBoardSize, Match.SecondTurnOrder, QuickStartDistance)]
    [InlineData(GameModeSampleFactory.QuickBoardSize, Match.ThirdTurnOrder, QuickStartDistance)]
    [InlineData(GameModeSampleFactory.QuickBoardSize, Match.FourthTurnOrder, QuickStartDistance)]
    [InlineData(GameModeSampleFactory.ClassicBoardSize, Match.FirstTurnOrder, ClassicStartDistance)]
    [InlineData(GameModeSampleFactory.ClassicBoardSize, Match.SecondTurnOrder, ClassicStartDistance)]
    [InlineData(GameModeSampleFactory.ClassicBoardSize, Match.ThirdTurnOrder, ClassicStartDistance)]
    [InlineData(GameModeSampleFactory.ClassicBoardSize, Match.FourthTurnOrder, ClassicStartDistance)]
    public void MeasureShortestPath_EmptyBoardFromStart_ReturnsBoardLength(
        byte boardSize,
        byte turnOrder,
        int expectedDistance)
    {
        Board board = CreateStartingBoard(boardSize);

        int distance = PathPolicy.MeasureShortestPath(board, turnOrder);

        Assert.Equal(expectedDistance, distance);
    }

    [Theory]
    [InlineData(LastIndex, OnGoalDistance)]
    [InlineData(BeforeLastIndex, OneStepDistance)]
    public void MeasureShortestPath_PawnNearGoal_ReturnsRowsLeft(int rowIndex, int expectedDistance)
    {
        var firstPawn = new BoardCoordinates(FirstIndex, rowIndex);
        Board board = CreateClassicBoard(firstPawn, _secondStart);

        int distance = PathPolicy.MeasureShortestPath(board, Match.FirstTurnOrder);

        Assert.Equal(expectedDistance, distance);
    }

    [Fact]
    public void MeasureShortestPath_WallInFrontOfPawn_ReturnsDetourLength()
    {
        Board board = CreateClassicBoard(_firstStart, _secondStart, _wallInFrontOfFirstStart);

        int distance = PathPolicy.MeasureShortestPath(board, Match.FirstTurnOrder);

        Assert.Equal(DetourDistance, distance);
    }

    [Fact]
    public void MeasureShortestPath_PawnInTheWay_ReturnsSameLength()
    {
        Board board = CreateClassicBoard(_firstStart, _inFrontOfFirstStart);

        int distance = PathPolicy.MeasureShortestPath(board, Match.FirstTurnOrder);

        Assert.Equal(ClassicStartDistance, distance);
    }

    [Fact]
    public void MeasureShortestPath_PawnEnclosed_ReturnsNoPath()
    {
        Board board = CreateClassicBoard(_corner, _secondStart, _cornerRoof, _cornerSide);

        int distance = PathPolicy.MeasureShortestPath(board, Match.FirstTurnOrder);

        Assert.Equal(PathPolicy.NoPath, distance);
    }

    [Fact]
    public void MeasureShortestPath_TurnOrderWithoutPawn_ThrowsArgumentOutOfRangeException()
    {
        Board board = CreateClassicBoard(_firstStart, _secondStart);

        Action measureShortestPath = () => PathPolicy.MeasureShortestPath(board, TurnOrderWithoutPawn);

        Assert.Throws<ArgumentOutOfRangeException>(measureShortestPath);
    }

    [Fact]
    public void MeasureShortestPath_NullBoard_ThrowsArgumentNullException()
    {
        Action measureShortestPath = () => PathPolicy.MeasureShortestPath(null!, Match.FirstTurnOrder);

        Assert.Throws<ArgumentNullException>(BoardParameterName, measureShortestPath);
    }

    [Fact]
    public void HasPathToGoal_PawnOnGoal_ReturnsTrue()
    {
        Board board = CreateClassicBoard(_firstColumnGoal, _secondStart);

        bool hasPathToGoal = PathPolicy.HasPathToGoal(board, Match.FirstTurnOrder);

        Assert.True(hasPathToGoal);
    }

    [Fact]
    public void HasPathToGoal_PawnEnclosed_ReturnsFalse()
    {
        Board board = CreateClassicBoard(_corner, _secondStart, _cornerRoof, _cornerSide);

        bool hasPathToGoal = PathPolicy.HasPathToGoal(board, Match.FirstTurnOrder);

        Assert.False(hasPathToGoal);
    }

    [Fact]
    public void HasPathToGoal_NullBoard_ThrowsArgumentNullException()
    {
        Action hasPathToGoal = () => PathPolicy.HasPathToGoal(null!, Match.FirstTurnOrder);

        Assert.Throws<ArgumentNullException>(BoardParameterName, hasPathToGoal);
    }

    private static Board CreateStartingBoard(byte boardSize)
    {
        var pawnsByTurnOrder = new Dictionary<byte, BoardCoordinates>
        {
            [Match.FirstTurnOrder] = BoardLayout.GetStartingCoordinates(boardSize, Match.FirstTurnOrder),
            [Match.SecondTurnOrder] = BoardLayout.GetStartingCoordinates(boardSize, Match.SecondTurnOrder),
            [Match.ThirdTurnOrder] = BoardLayout.GetStartingCoordinates(boardSize, Match.ThirdTurnOrder),
            [Match.FourthTurnOrder] = BoardLayout.GetStartingCoordinates(boardSize, Match.FourthTurnOrder),
        };
        return new Board(boardSize, pawnsByTurnOrder, []);
    }

    private static Board CreateClassicBoard(
        BoardCoordinates firstPawn,
        BoardCoordinates secondPawn,
        params Wall[] walls)
    {
        var pawnsByTurnOrder = new Dictionary<byte, BoardCoordinates>
        {
            [Match.FirstTurnOrder] = firstPawn,
            [Match.SecondTurnOrder] = secondPawn,
        };
        return new Board(GameModeSampleFactory.ClassicBoardSize, pawnsByTurnOrder, walls);
    }
}
