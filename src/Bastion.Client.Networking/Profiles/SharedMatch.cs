using System;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Networking.Ranking;

namespace Bastion.Client.Networking.Profiles;

public sealed record SharedMatch
{
    public SharedMatch(RankingGameMode gameMode, EndedMatchReason endReason, DateTime endedAt, SharedMatchResult result)
    {
        GameMode = gameMode;
        EndReason = endReason;
        EndedAt = endedAt;
        Result = result;
    }

    public RankingGameMode GameMode { get; }

    public EndedMatchReason EndReason { get; }

    public DateTime EndedAt { get; }

    public SharedMatchResult Result { get; }
}
