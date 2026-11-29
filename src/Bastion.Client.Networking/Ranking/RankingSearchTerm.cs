using System;

namespace Bastion.Client.Networking.Ranking;

public sealed record RankingSearchTerm
{
    public RankingSearchTerm(RankingGameMode gameMode, string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        GameMode = gameMode;
        Text = text;
    }

    public RankingGameMode GameMode { get; }

    public string Text { get; }
}
