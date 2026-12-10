using System.Collections.Generic;
using Bastion.Domain.Common;
using Bastion.Domain.Matches;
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

    private static readonly BoardCoordinates _firstStart = new(CenterIndex, FirstIndex);
    private static readonly BoardCoordinates _secondStart = new(CenterIndex, LastIndex);
    private static readonly BoardCoordinates _corner = new(FirstIndex, FirstIndex);
    private static readonly BoardCoordinates _centerGroove = new(CenterIndex, FourthIndex);

    private static readonly BoardCoordinates _rightOfCenterGroove = new(
        RightOfCenterIndex,
        FourthIndex);

    private static readonly BoardCoordinates _twoRightOfCenterGroove = new(
        TwoRightOfCenterIndex,
        FourthIndex);

    private static readonly BoardCoordinates _lowColumnGroove = new(ThirdIndex, ThirdIndex);
    private static readonly BoardCoordinates _highColumnGroove = new(ThirdIndex, FourthIndex);
    private static readonly BoardCoordinates _lastColumnGroove = new(LastIndex, FirstIndex);
    private static readonly BoardCoordinates _secondColumnGroove = new(SecondIndex, FirstIndex);

    private static readonly Wall _centerHorizontal = new(_centerGroove, WallOrientation.Horizontal);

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

    [Fact]
    public void FindRejection_GrooveOnLastColumn_RejectsOutOfBoard()
    {
        Board board = CreateBoard(_firstStart);
        var wall = new Wall(_lastColumnGroove, WallOrientation.Horizontal);
        var expectedRejection = new WallRejection(WallRejectionReason.OutOfBoard, BlockedTurnOrder: null);

        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, wall);

        Assert.Equal(expectedRejection, foundRejection.GetValue());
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

    private static Board CreateBoard(BoardCoordinates firstPawn, params Wall[] walls)
    {
        var pawnsByTurnOrder = new Dictionary<byte, BoardCoordinates>
        {
            [Match.FirstTurnOrder] = firstPawn,
            [Match.SecondTurnOrder] = _secondStart,
        };
        return new Board(GameModeSampleFactory.ClassicBoardSize, pawnsByTurnOrder, walls);
    }
}
