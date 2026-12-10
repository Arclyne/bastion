using System;
using Bastion.Domain.Matches.Boards;

namespace Bastion.Domain.Matches.Walls;

public sealed record Wall
{
    public Wall(BoardCoordinates groove, WallOrientation orientation)
    {
        ArgumentNullException.ThrowIfNull(groove);

        Groove = groove;
        Orientation = orientation;
    }

    public BoardCoordinates Groove { get; }

    public WallOrientation Orientation { get; }
}
