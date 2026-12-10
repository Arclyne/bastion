using System;
using System.Collections.Generic;
using Bastion.Client.Networking.Matchmaking;

namespace Bastion.Client.Networking.Notifications.Matchmaking;

public sealed class MatchFoundEventArgs : EventArgs
{
    public MatchFoundEventArgs(int matchId, FoundMatchFormat format, IReadOnlyList<FoundMatchParticipant> participants)
    {
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(participants);

        MatchId = matchId;
        Format = format;
        Participants = participants;
    }

    public int MatchId { get; }

    public FoundMatchFormat Format { get; }

    public IReadOnlyList<FoundMatchParticipant> Participants { get; }
}
