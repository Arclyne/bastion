using System;
using System.Collections.Generic;
using Bastion.Domain.Matchmaking;

namespace Bastion.Server.Application.Matchmaking;

public sealed record MatchPairing
{
    public MatchPairing(SearchChoice choice, IReadOnlyList<MatchSearch> players)
    {
        ArgumentNullException.ThrowIfNull(choice);
        ArgumentNullException.ThrowIfNull(players);

        Choice = choice;
        Players = players;
    }

    public SearchChoice Choice { get; }

    public IReadOnlyList<MatchSearch> Players { get; }
}
