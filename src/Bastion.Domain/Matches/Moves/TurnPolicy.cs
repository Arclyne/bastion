using System;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Matches.Walls;

namespace Bastion.Domain.Matches.Moves;

public static class TurnPolicy
{
    public static bool CanPlay(Board board, Participation participation)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(participation);

        return CanMovePawn(board, participation.TurnOrder)
            || (participation.HasWallsLeft() && WallPolicy.HasRoomForWall(board));
    }

    private static bool CanMovePawn(Board board, byte turnOrder)
    {
        return PawnMovePolicy.ListReachableSquares(board, turnOrder).Count > 0;
    }
}
