using System;
using System.Collections.Generic;
using Bastion.Domain.Matches;

namespace Bastion.Server.Application.Profiles;

public sealed record SharedRecord
{
    public SharedRecord(HeadToHeadScore score, IReadOnlyList<SharedMatchSummary> recentMatches)
    {
        ArgumentNullException.ThrowIfNull(score);
        ArgumentNullException.ThrowIfNull(recentMatches);

        Score = score;
        RecentMatches = recentMatches;
    }

    public static SharedRecord Empty { get; } = new SharedRecord(new HeadToHeadScore(0, 0, 0), []);

    public HeadToHeadScore Score { get; }

    public IReadOnlyList<SharedMatchSummary> RecentMatches { get; }
}
