namespace Bastion.Domain.Matches.Walls;

public sealed record WallRejection(WallRejectionReason Reason, byte? BlockedTurnOrder);
