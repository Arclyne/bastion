using System;

namespace Bastion.Client.Networking.Notifications.Matches;

public sealed class PawnMovedEventArgs : EventArgs
{
    public required int MatchId { get; init; }

    public required string MoverNickname { get; init; }

    public required string ToSquare { get; init; }

    public required byte NextTurnOrder { get; init; }

    public required short NextMoveNumber { get; init; }

    public required int? RemainingClockMilliseconds { get; init; }
}
