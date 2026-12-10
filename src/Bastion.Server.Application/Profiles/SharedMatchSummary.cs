using System;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.HeadToHead;

namespace Bastion.Server.Application.Profiles;

public sealed record SharedMatchSummary
{
    public SharedMatchSummary(
        GameModeCode gameModeCode,
        MatchEndReason endReason,
        DateTime endedAt,
        HeadToHeadOutcome outcome)
    {
        GameModeCode = gameModeCode;
        EndReason = endReason;
        EndedAt = endedAt;
        Outcome = outcome;
    }

    public GameModeCode GameModeCode { get; }

    public MatchEndReason EndReason { get; }

    public DateTime EndedAt { get; }

    public HeadToHeadOutcome Outcome { get; }
}
