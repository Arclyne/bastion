using System;
using Bastion.Client.Networking.Matches.Connection;

namespace Bastion.Client.Screens.Matches;

public sealed class MatchRejoinedEventArgs : EventArgs
{
    public MatchRejoinedEventArgs(RejoinedMatch rejoinedMatch)
    {
        ArgumentNullException.ThrowIfNull(rejoinedMatch);

        RejoinedMatch = rejoinedMatch;
    }

    public RejoinedMatch RejoinedMatch { get; }
}
