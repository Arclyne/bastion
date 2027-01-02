using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Server.Application.Matchmaking.Creation;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeTurnOrderShuffler : ITurnOrderShuffler
{
    public bool ShouldReverseOrder { get; set; }

    public Exception? Failure { get; set; }

    public IReadOnlyList<TPlayer> ShuffleTurnOrder<TPlayer>(IReadOnlyList<TPlayer> players)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        if (!ShouldReverseOrder)
        {
            return players;
        }

        IEnumerable<TPlayer> reversedPlayers = Enumerable.Reverse(players);
        return [.. reversedPlayers];
    }
}
