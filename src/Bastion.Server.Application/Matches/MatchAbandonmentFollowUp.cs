using System;

namespace Bastion.Server.Application.Matches;

public sealed record MatchAbandonmentFollowUp
{
    public MatchAbandonmentFollowUp(IMatchCloser closer, IMatchGate gate)
    {
        ArgumentNullException.ThrowIfNull(closer);
        ArgumentNullException.ThrowIfNull(gate);

        Closer = closer;
        Gate = gate;
    }

    public IMatchCloser Closer { get; }

    public IMatchGate Gate { get; }
}
