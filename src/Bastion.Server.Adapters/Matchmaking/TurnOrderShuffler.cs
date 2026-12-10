using System;
using System.Collections.Generic;
using Bastion.Server.Application.Matchmaking.Creation;

namespace Bastion.Server.Adapters.Matchmaking;

public sealed class TurnOrderShuffler : ITurnOrderShuffler
{
    public IReadOnlyList<TPlayer> ShuffleTurnOrder<TPlayer>(IReadOnlyList<TPlayer> players)
    {
        ArgumentNullException.ThrowIfNull(players);

        TPlayer[] shuffledPlayers = [.. players];
        Random.Shared.Shuffle(shuffledPlayers);
        return shuffledPlayers;
    }
}
