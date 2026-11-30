using System;
using Bastion.Domain.Matches;

namespace Bastion.Server.Application.PlayedMatches;

public sealed record SharedMatch
{
    public SharedMatch(byte gameModeId, MatchEndReason endReason, DateTime endedAt, SharedStandings standings)
    {
        ArgumentNullException.ThrowIfNull(standings);

        GameModeId = gameModeId;
        EndReason = endReason;
        EndedAt = endedAt;
        Standings = standings;
    }

    public byte GameModeId { get; }

    public MatchEndReason EndReason { get; }

    public DateTime EndedAt { get; }

    public SharedStandings Standings { get; }
}
