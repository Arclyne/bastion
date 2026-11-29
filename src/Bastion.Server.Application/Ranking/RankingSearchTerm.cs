using System;
using Bastion.Domain.GameModes;

namespace Bastion.Server.Application.Ranking;

public sealed record RankingSearchTerm
{
    public RankingSearchTerm(GameModeCode gameModeCode, string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        GameModeCode = gameModeCode;
        Text = text;
    }

    public GameModeCode GameModeCode { get; }

    public string Text { get; }
}
