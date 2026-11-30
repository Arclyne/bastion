using System;
using System.Collections.Generic;

namespace Bastion.Client.Networking.Profiles;

public sealed record SharedRecord
{
    public SharedRecord(HeadToHead score, IReadOnlyList<SharedMatch> recentMatches)
    {
        ArgumentNullException.ThrowIfNull(score);
        ArgumentNullException.ThrowIfNull(recentMatches);

        Score = score;
        RecentMatches = recentMatches;
    }

    public static SharedRecord Empty { get; } = new SharedRecord(new HeadToHead(0, 0, 0), []);

    public HeadToHead Score { get; }

    public IReadOnlyList<SharedMatch> RecentMatches { get; }
}
