using System;

namespace Bastion.Client.Networking.Matches.Moves;

public sealed class IllegalWallException : Exception
{
    public IllegalWallException(WallPlacementRejection rejection, byte? blockedTurnOrder, Exception innerException)
        : base($"The wall was rejected. Rejection={rejection}; BlockedTurn={blockedTurnOrder}", innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);

        Rejection = rejection;
        BlockedTurnOrder = blockedTurnOrder;
    }

    public WallPlacementRejection Rejection { get; }

    public byte? BlockedTurnOrder { get; }
}
