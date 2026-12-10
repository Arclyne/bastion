using System;

namespace Bastion.Client.Networking.Matches.Moves;

public sealed class NotYourTurnException : Exception
{
    public NotYourTurnException(byte currentTurnOrder, short nextMoveNumber, Exception innerException)
        : base(
            $"Another player has the turn or the move is out of order. CurrentTurnOrder={currentTurnOrder}; "
            + $"NextMoveNumber={nextMoveNumber}",
            innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);

        CurrentTurnOrder = currentTurnOrder;
        NextMoveNumber = nextMoveNumber;
    }

    public byte CurrentTurnOrder { get; }

    public short NextMoveNumber { get; }
}
