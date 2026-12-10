using System;
using System.Collections.Generic;

namespace Bastion.Domain.Matches.Boards;

public sealed record BoardStep(int ColumnStep, int RowStep)
{
    private const int Forward = 1;
    private const int Backward = -1;
    private const int Still = 0;

    private static readonly BoardStep _previousRow = new(Still, Backward);
    private static readonly BoardStep _previousColumn = new(Backward, Still);

    public static BoardStep NextRow { get; } = new(Still, Forward);

    public static BoardStep NextColumn { get; } = new(Forward, Still);

    public static IReadOnlyList<BoardStep> OrthogonalSteps { get; } =
    [
        NextRow,
        _previousRow,
        NextColumn,
        _previousColumn,
    ];

    public BoardCoordinates Advance(BoardCoordinates coordinates)
    {
        ArgumentNullException.ThrowIfNull(coordinates);

        int columnIndex = coordinates.ColumnIndex + ColumnStep;
        int rowIndex = coordinates.RowIndex + RowStep;
        return new BoardCoordinates(columnIndex, rowIndex);
    }

    public BoardStep GetOpposite()
    {
        int columnStep = ColumnStep * Backward;
        int rowStep = RowStep * Backward;
        return new BoardStep(columnStep, rowStep);
    }

    public bool IsBetweenRows()
    {
        return RowStep != Still;
    }
}
