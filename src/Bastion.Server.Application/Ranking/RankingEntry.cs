using System;
using Bastion.Server.Application.Accounts;

namespace Bastion.Server.Application.Ranking;

public sealed record RankingEntry
{
    public const int NoPosition = -1;

    public RankingEntry(PlayerIdentity player, int position, EloSummary eloSummary)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(eloSummary);

        Player = player;
        Position = position;
        EloSummary = eloSummary;
    }

    public PlayerIdentity Player { get; }

    public int Position { get; }

    public EloSummary EloSummary { get; }
}
