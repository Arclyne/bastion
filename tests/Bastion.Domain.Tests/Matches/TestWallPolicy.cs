using System.Collections.Generic;
using Bastion.Domain.Common;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Matches.Walls;
using Bastion.Domain.Tests.GameModes;
using Xunit;

namespace Bastion.Domain.Tests.Matches;

public sealed class TestWallPolicy
{
    private const int FirstIndex = 0;
    private const int SecondIndex = 1;
    private const int ThirdIndex = 2;
    private const int FourthIndex = 3;
    private const int CenterIndex = 4;
    private const int RightOfCenterIndex = 5;
    private const int TwoRightOfCenterIndex = 6;
    private const int LastIndex = 8;
    private const int BeforeFirstIndex = -1;
    private const int ClassicLastGrooveIndex = 7;
    private const int QuickLastIndex = 6;
    private const int QuickLastGrooveIndex = 5;

    private static readonly BoardCoordinates _firstStart = new(CenterIndex, FirstIndex);
    private static readonly BoardCoordinates _secondStart = new(CenterIndex, LastIndex);
    private static readonly BoardCoordinates _thirdStart = new(FirstIndex, CenterIndex);
    private static readonly BoardCoordinates _fourthStart = new(LastIndex, CenterIndex);
    private static readonly BoardCoordinates _corner = new(FirstIndex, FirstIndex);
    private static readonly BoardCoordinates _topCorner = new(FirstIndex, LastIndex);
    private static readonly BoardCoordinates _topCornerFloorGroove = new(FirstIndex, ClassicLastGrooveIndex);
    private static readonly BoardCoordinates _topCornerClosingGroove = new(SecondIndex, ClassicLastGrooveIndex);
    private static readonly BoardCoordinates _rightCorner = new(LastIndex, FirstIndex);
    private static readonly BoardCoordinates _rightCornerRoofGroove = new(ClassicLastGrooveIndex, FirstIndex);
    private static readonly BoardCoordinates _rightCornerClosingGroove = new(TwoRightOfCenterIndex, FirstIndex);
    private static readonly BoardCoordinates _centerGroove = new(CenterIndex, FourthIndex);

    private static readonly BoardCoordinates _leftOfCenterGroove = new(FourthIndex, FourthIndex);

    private static readonly BoardCoordinates _rightOfCenterGroove = new(
        RightOfCenterIndex,
        FourthIndex);

    private static readonly BoardCoordinates _twoRightOfCenterGroove = new(
        TwoRightOfCenterIndex,
        FourthIndex);

    private static readonly BoardCoordinates _lowColumnGroove = new(ThirdIndex, ThirdIndex);
    private static readonly BoardCoordinates _highColumnGroove = new(ThirdIndex, FourthIndex);
    private static readonly BoardCoordinates _secondColumnGroove = new(SecondIndex, FirstIndex);

    private static readonly Wall _centerHorizontal = new(_centerGroove, WallOrientation.Horizontal);

    private static readonly WallRejection _outOfBoardRejection = new(
        WallRejectionReason.OutOfBoard,
        BlockedTurnOrder: null);

    private static readonly WallRejection _grooveTakenRejection = new(
        WallRejectionReason.GrooveTaken,
        BlockedTurnOrder: null);

    [Fact]
    public void FindRejection_FreeGroove_ReturnsNone()
    {
        Board board = CreateBoard(_firstStart);

        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, _centerHorizontal);

        Assert.False(foundRejection.IsFound);
    }

    [Theory]
    [InlineData(GameModeSampleFactory.ClassicBoardSize, FirstIndex, WallOrientation.Horizontal)]
    [InlineData(GameModeSampleFactory.ClassicBoardSize, FirstIndex, WallOrientation.Vertical)]
    [InlineData(GameModeSampleFactory.ClassicBoardSize, ClassicLastGrooveIndex, WallOrientation.Horizontal)]
    [InlineData(GameModeSampleFactory.ClassicBoardSize, ClassicLastGrooveIndex, WallOrientation.Vertical)]
    [InlineData(GameModeSampleFactory.QuickBoardSize, QuickLastGrooveIndex, WallOrientation.Horizontal)]
    [InlineData(GameModeSampleFactory.QuickBoardSize, QuickLastGrooveIndex, WallOrientation.Vertical)]
    public void FindRejection_GrooveOnBoardEdge_ReturnsNone(
        byte boardSize,
        int grooveIndex,
        WallOrientation orientation)
    {
        Board board = CreateStartingBoard(boardSize);
        var wall = new Wall(new BoardCoordinates(grooveIndex, grooveIndex), orientation);

        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, wall);

        Assert.False(foundRejection.IsFound);
    }

    [Theory]
    [InlineData(GameModeSampleFactory.ClassicBoardSize, LastIndex, WallOrientation.Horizontal)]
    [InlineData(GameModeSampleFactory.ClassicBoardSize, LastIndex, WallOrientation.Vertical)]
    [InlineData(GameModeSampleFactory.QuickBoardSize, QuickLastIndex, WallOrientation.Horizontal)]
    [InlineData(GameModeSampleFactory.QuickBoardSize, QuickLastIndex, WallOrientation.Vertical)]
    public void FindRejection_GrooveOnLastColumn_RejectsOutOfBoard(
        byte boardSize,
        int lastIndex,
        WallOrientation orientation)
    {
        Board board = CreateStartingBoard(boardSize);
        var wall = new Wall(new BoardCoordinates(lastIndex, FirstIndex), orientation);

        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, wall);

        Assert.Equal(_outOfBoardRejection, foundRejection.GetValue());
    }

    [Theory]
    [InlineData(GameModeSampleFactory.ClassicBoardSize, LastIndex, WallOrientation.Horizontal)]
    [InlineData(GameModeSampleFactory.ClassicBoardSize, LastIndex, WallOrientation.Vertical)]
    [InlineData(GameModeSampleFactory.QuickBoardSize, QuickLastIndex, WallOrientation.Horizontal)]
    [InlineData(GameModeSampleFactory.QuickBoardSize, QuickLastIndex, WallOrientation.Vertical)]
    public void FindRejection_GrooveOnLastRow_RejectsOutOfBoard(
        byte boardSize,
        int lastIndex,
        WallOrientation orientation)
    {
        Board board = CreateStartingBoard(boardSize);
        var wall = new Wall(new BoardCoordinates(FirstIndex, lastIndex), orientation);

        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, wall);

        Assert.Equal(_outOfBoardRejection, foundRejection.GetValue());
    }

    [Theory]
    [InlineData(BeforeFirstIndex, FirstIndex)]
    [InlineData(FirstIndex, BeforeFirstIndex)]
    public void FindRejection_GrooveBeforeFirstIndex_RejectsOutOfBoard(int columnIndex, int rowIndex)
    {
        Board board = CreateStartingBoard(GameModeSampleFactory.ClassicBoardSize);
        var wall = new Wall(new BoardCoordinates(columnIndex, rowIndex), WallOrientation.Horizontal);

        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, wall);

        Assert.Equal(_outOfBoardRejection, foundRejection.GetValue());
    }

    [Fact]
    public void FindRejection_SameWallPlaced_RejectsGrooveTaken()
    {
        Board board = CreateBoard(_firstStart, _centerHorizontal);

        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, _centerHorizontal);

        Assert.Equal(_grooveTakenRejection, foundRejection.GetValue());
    }

    [Fact]
    public void FindRejection_CrossingWallPlaced_RejectsGrooveTaken()
    {
        Board board = CreateBoard(_firstStart, _centerHorizontal);
        var crossingWall = new Wall(_centerGroove, WallOrientation.Vertical);

        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, crossingWall);

        Assert.Equal(_grooveTakenRejection, foundRejection.GetValue());
    }

    [Fact]
    public void FindRejection_HalfOverlappingWall_RejectsGrooveTaken()
    {
        Board board = CreateBoard(_firstStart, _centerHorizontal);
        var overlappingWall = new Wall(_rightOfCenterGroove, WallOrientation.Horizontal);

        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, overlappingWall);

        Assert.Equal(_grooveTakenRejection, foundRejection.GetValue());
    }

    [Fact]
    public void FindRejection_WallRightAfterPlacedOne_ReturnsNone()
    {
        Board board = CreateBoard(_firstStart, _centerHorizontal);
        var followingWall = new Wall(_twoRightOfCenterGroove, WallOrientation.Horizontal);

        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, followingWall);

        Assert.False(foundRejection.IsFound);
    }

    [Fact]
    public void FindRejection_HalfOverlappingVerticalWall_RejectsGrooveTaken()
    {
        var placedWall = new Wall(_lowColumnGroove, WallOrientation.Vertical);
        Board board = CreateBoard(_firstStart, placedWall);
        var overlappingWall = new Wall(_highColumnGroove, WallOrientation.Vertical);

        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, overlappingWall);

        Assert.Equal(_grooveTakenRejection, foundRejection.GetValue());
    }

    [Fact]
    public void FindRejection_WallClosingCornerPocket_RejectsBlockingFirstPlayer()
    {
        var roofWall = new Wall(_corner, WallOrientation.Horizontal);
        Board board = CreateBoard(_corner, roofWall);
        var closingWall = new Wall(_secondColumnGroove, WallOrientation.Vertical);
        var expectedRejection = new WallRejection(WallRejectionReason.WouldBlockPlayer, Match.FirstTurnOrder);

        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, closingWall);

        Assert.Equal(expectedRejection, foundRejection.GetValue());
    }

    [Fact]
    public void FindRejection_HalfOverlappingWallBeforePlacedOne_RejectsGrooveTaken()
    {
        Board board = CreateBoard(_firstStart, _centerHorizontal);
        var overlappingWall = new Wall(_leftOfCenterGroove, WallOrientation.Horizontal);

        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, overlappingWall);

        Assert.Equal(_grooveTakenRejection, foundRejection.GetValue());
    }

    [Fact]
    public void FindRejection_HalfOverlappingVerticalWallBeforePlacedOne_RejectsGrooveTaken()
    {
        var placedWall = new Wall(_highColumnGroove, WallOrientation.Vertical);
        Board board = CreateBoard(_firstStart, placedWall);
        var overlappingWall = new Wall(_lowColumnGroove, WallOrientation.Vertical);

        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, overlappingWall);

        Assert.Equal(_grooveTakenRejection, foundRejection.GetValue());
    }

    [Fact]
    public void FindRejection_HorizontalCrossingPlacedVertical_RejectsGrooveTaken()
    {
        var placedWall = new Wall(_centerGroove, WallOrientation.Vertical);
        Board board = CreateBoard(_firstStart, placedWall);

        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, _centerHorizontal);

        Assert.Equal(_grooveTakenRejection, foundRejection.GetValue());
    }

    [Fact]
    public void FindRejection_WallClosingTopCornerPocket_RejectsBlockingSecondPlayer()
    {
        var floorWall = new Wall(_topCornerFloorGroove, WallOrientation.Horizontal);
        Board board = CreateFourPlayerBoard(Match.SecondTurnOrder, _topCorner, floorWall);
        var closingWall = new Wall(_topCornerClosingGroove, WallOrientation.Vertical);
        var expectedRejection = new WallRejection(WallRejectionReason.WouldBlockPlayer, Match.SecondTurnOrder);

        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, closingWall);

        Assert.Equal(expectedRejection, foundRejection.GetValue());
    }

    [Fact]
    public void FindRejection_WallClosingCornerPocket_RejectsBlockingThirdPlayer()
    {
        var roofWall = new Wall(_corner, WallOrientation.Horizontal);
        Board board = CreateFourPlayerBoard(Match.ThirdTurnOrder, _corner, roofWall);
        var closingWall = new Wall(_secondColumnGroove, WallOrientation.Vertical);
        var expectedRejection = new WallRejection(WallRejectionReason.WouldBlockPlayer, Match.ThirdTurnOrder);

        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, closingWall);

        Assert.Equal(expectedRejection, foundRejection.GetValue());
    }

    [Fact]
    public void FindRejection_WallClosingRightCornerPocket_RejectsBlockingFourthPlayer()
    {
        var roofWall = new Wall(_rightCornerRoofGroove, WallOrientation.Horizontal);
        Board board = CreateFourPlayerBoard(Match.FourthTurnOrder, _rightCorner, roofWall);
        var closingWall = new Wall(_rightCornerClosingGroove, WallOrientation.Vertical);
        var expectedRejection = new WallRejection(WallRejectionReason.WouldBlockPlayer, Match.FourthTurnOrder);

        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, closingWall);

        Assert.Equal(expectedRejection, foundRejection.GetValue());
    }

    [Fact]
    public void HasRoomForWall_OpenBoard_ReturnsTrue()
    {
        Board board = CreateBoard(_firstStart);

        Assert.True(WallPolicy.HasRoomForWall(board));
    }

    [Fact]
    public void HasRoomForWall_EveryGrooveTaken_ReturnsFalse()
    {
        Wall[] walls = CreateWallsEvery(SecondIndex, WallOrientation.Horizontal);
        Board board = CreateBoard(_firstStart, walls);

        Assert.False(WallPolicy.HasRoomForWall(board));
    }

    [Theory]
    [InlineData(WallOrientation.Horizontal)]
    [InlineData(WallOrientation.Vertical)]
    public void HasRoomForWall_OneOrientationFits_ReturnsTrue(WallOrientation takenOrientation)
    {
        Wall[] walls = CreateWallsEvery(ThirdIndex, takenOrientation);
        Board board = CreateBoard(_firstStart, walls);

        Assert.True(WallPolicy.HasRoomForWall(board));
    }

    private static Wall[] CreateWallsEvery(int grooveStep, WallOrientation orientation)
    {
        var walls = new List<Wall>();
        for (int alongIndex = FirstIndex; alongIndex <= ClassicLastGrooveIndex; alongIndex += grooveStep)
        {
            for (int acrossIndex = FirstIndex; acrossIndex <= ClassicLastGrooveIndex; acrossIndex++)
            {
                BoardCoordinates groove = orientation == WallOrientation.Horizontal
                    ? new BoardCoordinates(alongIndex, acrossIndex)
                    : new BoardCoordinates(acrossIndex, alongIndex);
                walls.Add(new Wall(groove, orientation));
            }
        }

        return [.. walls];
    }

    private static Board CreateBoard(BoardCoordinates firstPawn, params Wall[] walls)
    {
        var pawnsByTurnOrder = new Dictionary<byte, BoardCoordinates>
        {
            [Match.FirstTurnOrder] = firstPawn,
            [Match.SecondTurnOrder] = _secondStart,
        };
        return new Board(GameModeSampleFactory.ClassicBoardSize, pawnsByTurnOrder, walls);
    }

    private static Board CreateStartingBoard(byte boardSize)
    {
        var pawnsByTurnOrder = new Dictionary<byte, BoardCoordinates>
        {
            [Match.FirstTurnOrder] = BoardLayout.GetStartingCoordinates(boardSize, Match.FirstTurnOrder),
            [Match.SecondTurnOrder] = BoardLayout.GetStartingCoordinates(boardSize, Match.SecondTurnOrder),
        };
        Wall[] noWalls = [];
        return new Board(boardSize, pawnsByTurnOrder, noWalls);
    }

    private static Board CreateFourPlayerBoard(byte enclosedTurnOrder, BoardCoordinates enclosedPawn, Wall placedWall)
    {
        var pawnsByTurnOrder = new Dictionary<byte, BoardCoordinates>
        {
            [Match.FirstTurnOrder] = _firstStart,
            [Match.SecondTurnOrder] = _secondStart,
            [Match.ThirdTurnOrder] = _thirdStart,
            [Match.FourthTurnOrder] = _fourthStart,
            [enclosedTurnOrder] = enclosedPawn,
        };
        Wall[] walls = [placedWall];
        return new Board(GameModeSampleFactory.ClassicBoardSize, pawnsByTurnOrder, walls);
    }
}
