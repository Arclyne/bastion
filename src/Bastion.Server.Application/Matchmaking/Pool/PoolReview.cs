using System;
using System.Collections.Generic;
using Bastion.Domain.Matchmaking;

namespace Bastion.Server.Application.Matchmaking.Pool;

public sealed record PoolReview
{
    public PoolReview(IReadOnlyList<MatchPairing> pairings, IReadOnlyList<PresenceRequest> presenceRequests)
    {
        ArgumentNullException.ThrowIfNull(pairings);
        ArgumentNullException.ThrowIfNull(presenceRequests);

        Pairings = pairings;
        PresenceRequests = presenceRequests;
    }

    public IReadOnlyList<MatchSearch> ExpiredSearches { get; init; } = [];

    public IReadOnlyList<MatchSearch> UnpairableSearches { get; init; } = [];

    public IReadOnlyList<MatchPairing> Pairings { get; }

    public IReadOnlyList<PresenceRequest> PresenceRequests { get; }
}
