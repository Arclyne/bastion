using System;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.Matches.Boards;

namespace Bastion.Domain.Matches.Walls;

public static class WallPolicy
{
    private const string NoBlockedPlayerKey = "Reason=WouldBlockPlayer";

    private static readonly WallOrientation[] _orientations = [WallOrientation.Horizontal, WallOrientation.Vertical];

    public static Lookup<WallRejection> FindRejection(Board board, Wall wall)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(wall);

        if (!IsGrooveOnBoard(board.Size, wall.Groove))
        {
            var outOfBoard = new WallRejection(WallRejectionReason.OutOfBoard, BlockedTurnOrder: null);
            return Lookup.Found(outOfBoard);
        }

        if (IsGrooveTaken(board, wall))
        {
            var grooveTaken = new WallRejection(WallRejectionReason.GrooveTaken, BlockedTurnOrder: null);
            return Lookup.Found(grooveTaken);
        }

        Board boardWithWall = board.CopyWithWall(wall);
        Lookup<WallRejection> foundBlocking = FindBlockedPlayer(boardWithWall);
        return foundBlocking;
    }

    public static bool HasRoomForWall(Board board)
    {
        ArgumentNullException.ThrowIfNull(board);

        int groovesPerLine = BoardLayout.GetLastIndex(board.Size);
        for (int columnIndex = 0; columnIndex < groovesPerLine; columnIndex++)
        {
            for (int rowIndex = 0; rowIndex < groovesPerLine; rowIndex++)
            {
                var groove = new BoardCoordinates(columnIndex, rowIndex);
                if (CanHoldWall(board, groove))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static bool IsGrooveOnBoard(byte boardSize, BoardCoordinates groove)
    {
        ArgumentNullException.ThrowIfNull(groove);

        int lastIndex = BoardLayout.GetLastIndex(boardSize);
        return BoardLayout.AreIndexesBelow(groove, lastIndex);
    }

    private static bool CanHoldWall(Board board, BoardCoordinates groove)
    {
        return _orientations
            .Select(orientation => new Wall(groove, orientation))
            .Any(wall => !FindRejection(board, wall).IsFound);
    }

    private static bool IsGrooveTaken(Board board, Wall wall)
    {
        WallOrientation crossingOrientation = wall.Orientation == WallOrientation.Horizontal
            ? WallOrientation.Vertical
            : WallOrientation.Horizontal;
        var crossingWall = new Wall(wall.Groove, crossingOrientation);
        if (board.HasWall(wall) || board.HasWall(crossingWall))
        {
            return true;
        }

        BoardStep alongWall = wall.Orientation == WallOrientation.Horizontal
            ? BoardStep.NextColumn
            : BoardStep.NextRow;
        BoardStep backAlongWall = alongWall.GetOpposite();
        BoardCoordinates nextGroove = alongWall.Advance(wall.Groove);
        BoardCoordinates previousGroove = backAlongWall.Advance(wall.Groove);
        var nextWall = new Wall(nextGroove, wall.Orientation);
        var previousWall = new Wall(previousGroove, wall.Orientation);
        return board.HasWall(nextWall) || board.HasWall(previousWall);
    }

    private static Lookup<WallRejection> FindBlockedPlayer(Board boardWithWall)
    {
        foreach (byte turnOrder in boardWithWall.ListTurnOrders())
        {
            if (!PathPolicy.HasPathToGoal(boardWithWall, turnOrder))
            {
                var blocking = new WallRejection(WallRejectionReason.WouldBlockPlayer, turnOrder);
                return Lookup.Found(blocking);
            }
        }

        return Lookup.Missing<WallRejection>(NoBlockedPlayerKey);
    }
}
