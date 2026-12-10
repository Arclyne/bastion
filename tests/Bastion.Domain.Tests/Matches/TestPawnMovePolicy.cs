using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Matches.Moves;
using Bastion.Domain.Matches.Walls;
using Bastion.Domain.Tests.GameModes;
using Xunit;

namespace Bastion.Domain.Tests.Matches;

public sealed class TestPawnMovePolicy
{
    private const int OpenBoardReachableCount = 4;
    private const int CornerReachableCount = 2;
    private const int FirstIndex = 0;
    private const int TwoBehindIndex = 2;
    private const int LeftIndex = 3;
    private const int CenterIndex = 4;
    private const int AheadIndex = 5;
    private const int TwoAheadIndex = 6;
    private const int BehindIndex = 3;
    private const int RightIndex = 5;
    private const int TwoRightIndex = 6;
    private const int BeforeLastIndex = 7;
    private const int LastIndex = 8;

    private static readonly BoardCoordinates _corner = new(FirstIndex, FirstIndex);
    private static readonly BoardCoordinates _center = new(CenterIndex, CenterIndex);
    private static readonly BoardCoordinates _aheadOfCenter = new(CenterIndex, AheadIndex);
    private static readonly BoardCoordinates _twoAheadOfCenter = new(CenterIndex, TwoAheadIndex);
    private static readonly BoardCoordinates _leftOfAhead = new(LeftIndex, AheadIndex);
    private static readonly BoardCoordinates _rightOfAhead = new(RightIndex, AheadIndex);
    private static readonly BoardCoordinates _rightOfBehind = new(RightIndex, BehindIndex);
    private static readonly BoardCoordinates _rightOfCenter = new(RightIndex, CenterIndex);
    private static readonly BoardCoordinates _twoRightOfCenter = new(TwoRightIndex, CenterIndex);
    private static readonly BoardCoordinates _behindCenter = new(CenterIndex, BehindIndex);
    private static readonly BoardCoordinates _twoBehindCenter = new(CenterIndex, TwoBehindIndex);
    private static readonly BoardCoordinates _rightOfLastRow = new(RightIndex, LastIndex);
    private static readonly BoardCoordinates _beforeLastRow = new(CenterIndex, BeforeLastIndex);
    private static readonly BoardCoordinates _lastRow = new(CenterIndex, LastIndex);
    private static readonly BoardCoordinates _leftOfLastRow = new(LeftIndex, LastIndex);
    private static readonly BoardCoordinates _leftOfBeforeLastRow = new(LeftIndex, BeforeLastIndex);
    private static readonly Wall _wallBehindRival = new(_aheadOfCenter, WallOrientation.Horizontal);

    [Fact]
    public void ListReachableSquares_PawnInOpenBoard_ReturnsFourNeighbors()
    {
        Board board = CreateBoard(_center, _corner);

        IReadOnlyList<BoardCoordinates> reachableSquares = PawnMovePolicy.ListReachableSquares(board, Match.FirstTurnOrder);

        Assert.Equal(OpenBoardReachableCount, reachableSquares.Count);
    }

    [Theory]
    [InlineData(FirstIndex, FirstIndex)]
    [InlineData(LastIndex, FirstIndex)]
    [InlineData(FirstIndex, LastIndex)]
    [InlineData(LastIndex, LastIndex)]
    public void ListReachableSquares_PawnInCorner_ReturnsTwoNeighbors(int columnIndex, int rowIndex)
    {
        var corner = new BoardCoordinates(columnIndex, rowIndex);
        Board board = CreateBoard(corner, _center);

        IReadOnlyList<BoardCoordinates> reachableSquares = PawnMovePolicy.ListReachableSquares(board, Match.FirstTurnOrder);

        Assert.Equal(CornerReachableCount, reachableSquares.Count);
    }

    [Fact]
    public void ListReachableSquares_RivalAhead_IncludesStraightJump()
    {
        Board board = CreateBoard(_center, _aheadOfCenter);

        IReadOnlyList<BoardCoordinates> reachableSquares = PawnMovePolicy.ListReachableSquares(board, Match.FirstTurnOrder);

        Assert.Contains(_twoAheadOfCenter, reachableSquares);
    }

    [Fact]
    public void ListReachableSquares_RivalAhead_ExcludesRivalSquare()
    {
        Board board = CreateBoard(_center, _aheadOfCenter);

        IReadOnlyList<BoardCoordinates> reachableSquares = PawnMovePolicy.ListReachableSquares(board, Match.FirstTurnOrder);

        Assert.DoesNotContain(_aheadOfCenter, reachableSquares);
    }

    [Fact]
    public void ListReachableSquares_RivalAgainstEdge_IncludesBothDiagonalJumps()
    {
        Board board = CreateBoard(_beforeLastRow, _lastRow);
        HashSet<BoardCoordinates> diagonalJumps = [_leftOfLastRow, _rightOfLastRow];

        IReadOnlyList<BoardCoordinates> reachableSquares = PawnMovePolicy.ListReachableSquares(board, Match.FirstTurnOrder);

        Assert.Superset(diagonalJumps, reachableSquares.ToHashSet());
    }

    [Fact]
    public void ListReachableSquares_PawnBehindRival_IncludesBothDiagonalJumps()
    {
        var pawnsByTurnOrder = new Dictionary<byte, BoardCoordinates>
        {
            [Match.FirstTurnOrder] = _center,
            [Match.SecondTurnOrder] = _aheadOfCenter,
            [Match.ThirdTurnOrder] = _twoAheadOfCenter,
        };
        Wall[] noWalls = [];
        var board = new Board(GameModeSampleFactory.ClassicBoardSize, pawnsByTurnOrder, noWalls);
        HashSet<BoardCoordinates> diagonalJumps = [_leftOfAhead, _rightOfAhead];

        IReadOnlyList<BoardCoordinates> reachableSquares = PawnMovePolicy.ListReachableSquares(board, Match.FirstTurnOrder);

        Assert.Superset(diagonalJumps, reachableSquares.ToHashSet());
    }

    [Fact]
    public void ListReachableSquares_WallAhead_ExcludesSquareBehindWall()
    {
        var wallAhead = new Wall(_center, WallOrientation.Horizontal);
        Board board = CreateBoard(_center, _corner, wallAhead);

        IReadOnlyList<BoardCoordinates> reachableSquares = PawnMovePolicy.ListReachableSquares(board, Match.FirstTurnOrder);

        Assert.DoesNotContain(_aheadOfCenter, reachableSquares);
    }

    [Fact]
    public void ListReachableSquares_WallBehindRival_ExcludesStraightJump()
    {
        Board board = CreateBoard(_center, _aheadOfCenter, _wallBehindRival);

        IReadOnlyList<BoardCoordinates> reachableSquares = PawnMovePolicy.ListReachableSquares(board, Match.FirstTurnOrder);

        Assert.DoesNotContain(_twoAheadOfCenter, reachableSquares);
    }

    [Fact]
    public void ListReachableSquares_WallBehindRival_IncludesBothDiagonalJumps()
    {
        Board board = CreateBoard(_center, _aheadOfCenter, _wallBehindRival);
        HashSet<BoardCoordinates> diagonalJumps = [_leftOfAhead, _rightOfAhead];

        IReadOnlyList<BoardCoordinates> reachableSquares = PawnMovePolicy.ListReachableSquares(board, Match.FirstTurnOrder);

        Assert.Superset(diagonalJumps, reachableSquares.ToHashSet());
    }

    [Fact]
    public void ListReachableSquares_RivalBeside_IncludesSideJump()
    {
        Board board = CreateBoard(_center, _rightOfCenter);

        IReadOnlyList<BoardCoordinates> reachableSquares = PawnMovePolicy.ListReachableSquares(board, Match.FirstTurnOrder);

        Assert.Contains(_twoRightOfCenter, reachableSquares);
    }

    [Fact]
    public void ListReachableSquares_RivalBehind_IncludesBackwardJump()
    {
        Board board = CreateBoard(_center, _behindCenter);

        IReadOnlyList<BoardCoordinates> reachableSquares = PawnMovePolicy.ListReachableSquares(board, Match.FirstTurnOrder);

        Assert.Contains(_twoBehindCenter, reachableSquares);
    }

    [Fact]
    public void ListReachableSquares_WallBehindRivalBeside_IncludesBothDiagonalJumps()
    {
        var wallBehindRival = new Wall(_rightOfCenter, WallOrientation.Vertical);
        Board board = CreateBoard(_center, _rightOfCenter, wallBehindRival);
        HashSet<BoardCoordinates> diagonalJumps = [_rightOfAhead, _rightOfBehind];

        IReadOnlyList<BoardCoordinates> reachableSquares = PawnMovePolicy.ListReachableSquares(board, Match.FirstTurnOrder);

        Assert.Superset(diagonalJumps, reachableSquares.ToHashSet());
    }

    [Fact]
    public void ListReachableSquares_WallBesideRival_ExcludesThatDiagonal()
    {
        var wallBesideRival = new Wall(_leftOfBeforeLastRow, WallOrientation.Vertical);
        Board board = CreateBoard(_beforeLastRow, _lastRow, wallBesideRival);

        IReadOnlyList<BoardCoordinates> reachableSquares = PawnMovePolicy.ListReachableSquares(board, Match.FirstTurnOrder);

        Assert.DoesNotContain(_leftOfLastRow, reachableSquares);
    }

    private static Board CreateBoard(BoardCoordinates firstPawn, BoardCoordinates secondPawn, params Wall[] walls)
    {
        var pawnsByTurnOrder = new Dictionary<byte, BoardCoordinates>
        {
            [Match.FirstTurnOrder] = firstPawn,
            [Match.SecondTurnOrder] = secondPawn,
        };
        return new Board(GameModeSampleFactory.ClassicBoardSize, pawnsByTurnOrder, walls);
    }
}
