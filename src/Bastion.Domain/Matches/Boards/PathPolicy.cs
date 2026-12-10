using System;
using System.Collections.Generic;
using System.Linq;

namespace Bastion.Domain.Matches.Boards;

public static class PathPolicy
{
    public const int NoPath = -1;

    private const int StartDistance = 0;
    private const int StepDistance = 1;

    public static int MeasureShortestPath(Board board, byte turnOrder)
    {
        ArgumentNullException.ThrowIfNull(board);

        BoardCoordinates start = board.GetPawnCoordinates(turnOrder);
        var visitedSquares = new HashSet<BoardCoordinates> { start };
        var pendingSquares = new Queue<(BoardCoordinates Square, int Distance)>();
        pendingSquares.Enqueue((start, StartDistance));
        while (pendingSquares.Count > 0)
        {
            (BoardCoordinates square, int distance) = pendingSquares.Dequeue();
            if (BoardLayout.IsGoal(board.Size, turnOrder, square))
            {
                return distance;
            }

            int nextDistance = distance + StepDistance;
            foreach (BoardCoordinates neighbor in ListOpenNeighbors(board, square))
            {
                if (visitedSquares.Add(neighbor))
                {
                    pendingSquares.Enqueue((neighbor, nextDistance));
                }
            }
        }

        return NoPath;
    }

    public static bool HasPathToGoal(Board board, byte turnOrder)
    {
        ArgumentNullException.ThrowIfNull(board);

        int pathLength = MeasureShortestPath(board, turnOrder);
        return pathLength != NoPath;
    }

    private static List<BoardCoordinates> ListOpenNeighbors(Board board, BoardCoordinates square)
    {
        IEnumerable<BoardCoordinates> openNeighbors = BoardStep.OrthogonalSteps
            .Where(step => board.IsStepOpen(square, step))
            .Select(step => step.Advance(square));
        List<BoardCoordinates> neighbors = [.. openNeighbors];
        return neighbors;
    }
}
