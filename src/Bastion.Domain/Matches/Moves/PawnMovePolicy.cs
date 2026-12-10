using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Matches.Boards;

namespace Bastion.Domain.Matches.Moves;

public static class PawnMovePolicy
{
    public static IReadOnlyList<BoardCoordinates> ListReachableSquares(Board board, byte turnOrder)
    {
        ArgumentNullException.ThrowIfNull(board);

        BoardCoordinates pawn = board.GetPawnCoordinates(turnOrder);
        var reachableSquares = new List<BoardCoordinates>();
        foreach (BoardStep step in BoardStep.OrthogonalSteps)
        {
            List<BoardCoordinates> squaresInDirection = ListSquaresInDirection(board, pawn, step);
            reachableSquares.AddRange(squaresInDirection);
        }

        return reachableSquares;
    }

    private static List<BoardCoordinates> ListSquaresInDirection(Board board, BoardCoordinates pawn, BoardStep step)
    {
        if (!board.IsStepOpen(pawn, step))
        {
            return [];
        }

        BoardCoordinates neighbor = step.Advance(pawn);
        if (!board.IsOccupied(neighbor))
        {
            return [neighbor];
        }

        if (CanStepFrom(board, neighbor, step))
        {
            BoardCoordinates straightLanding = step.Advance(neighbor);
            return [straightLanding];
        }

        List<BoardCoordinates> diagonalLandings = ListDiagonalLandings(board, neighbor, step);
        return diagonalLandings;
    }

    private static List<BoardCoordinates> ListDiagonalLandings(
        Board board,
        BoardCoordinates jumpedPawn,
        BoardStep step)
    {
        var firstSide = new BoardStep(step.RowStep, step.ColumnStep);
        BoardStep secondSide = firstSide.GetOpposite();
        BoardStep[] sides = [firstSide, secondSide];
        IEnumerable<BoardCoordinates> diagonalLandings = sides
            .Where(side => CanStepFrom(board, jumpedPawn, side))
            .Select(side => side.Advance(jumpedPawn));
        List<BoardCoordinates> landings = [.. diagonalLandings];
        return landings;
    }

    private static bool CanStepFrom(Board board, BoardCoordinates from, BoardStep step)
    {
        BoardCoordinates landing = step.Advance(from);
        return board.IsStepOpen(from, step) && !board.IsOccupied(landing);
    }
}
