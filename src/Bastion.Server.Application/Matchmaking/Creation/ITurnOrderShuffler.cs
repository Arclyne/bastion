using System.Collections.Generic;

namespace Bastion.Server.Application.Matchmaking.Creation;

public interface ITurnOrderShuffler
{
    IReadOnlyList<TPlayer> ShuffleTurnOrder<TPlayer>(IReadOnlyList<TPlayer> players);
}
