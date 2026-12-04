using System;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Profiles;
using Bastion.Contracts.Leaderboards;

namespace Bastion.Client.Networking.Ranking;

public sealed record RankingEntry
{
    public const int NoPosition = LeaderboardEntry.NoPosition;

    public RankingEntry(PlayerTag player, PlayerAvatar avatar, int position, EloSummary eloSummary)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(avatar);
        ArgumentNullException.ThrowIfNull(eloSummary);

        Player = player;
        Avatar = avatar;
        Position = position;
        EloSummary = eloSummary;
    }

    public PlayerTag Player { get; }

    public PlayerAvatar Avatar { get; }

    public int Position { get; }

    public EloSummary EloSummary { get; }
}
