using System;
using System.Collections.Generic;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Ranking;

namespace Bastion.Client.Networking.MatchHistory;

public sealed record HistoryLineup
{
    public HistoryLineup(RankingGameMode gameMode, bool isRanked, IReadOnlyList<PlayerTag> rivals)
    {
        ArgumentNullException.ThrowIfNull(rivals);

        GameMode = gameMode;
        IsRanked = isRanked;
        Rivals = rivals;
    }

    public RankingGameMode GameMode { get; }

    public bool IsRanked { get; }

    public IReadOnlyList<PlayerTag> Rivals { get; }
}
