namespace Bastion.Domain.Matches.Walls;

public enum WallRejectionReason
{
    NoWallsLeft,
    OutOfBoard,
    GrooveTaken,
    WouldBlockPlayer,
}
