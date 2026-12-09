using System;
using System.Collections.Generic;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Ranking;

namespace Bastion.Client.Networking.MatchHistory;

public sealed record HistoryLineup
{
    public HistoryLineup(RankingGameMode gameMode, IReadOnlyList<PlayerTag> rivals)
    {
        ArgumentNullException.ThrowIfNull(rivals);

        GameMode = gameMode;
        Rivals = rivals;
    }

    public RankingGameMode GameMode { get; }

    public IReadOnlyList<PlayerTag> Rivals { get; }
}
