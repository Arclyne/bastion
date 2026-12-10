using System;

namespace Bastion.Client.Networking.Notifications.Matches;

public sealed class OpponentConnectionEventArgs : EventArgs
{
    public required int MatchId { get; init; }

    public required byte TurnOrder { get; init; }
}
