using System;
using Bastion.Client.Networking.Friends;
using Bastion.Contracts.Leaderboards;

namespace Bastion.Client.Networking.Ranking;

public sealed record RankingEntry
{
    public const int NoPosition = LeaderboardEntry.NoPosition;

    public RankingEntry(PlayerTag player, int position, EloSummary eloSummary)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(eloSummary);

        Player = player;
        Position = position;
        EloSummary = eloSummary;
    }

    public PlayerTag Player { get; }

    public int Position { get; }

    public EloSummary EloSummary { get; }
}
