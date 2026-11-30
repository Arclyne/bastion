using System;
using Bastion.Domain.GameModes;

namespace Bastion.Server.Application.PlayedMatches;

public sealed record PlayedMatchEntry
{
    public PlayedMatchEntry(PlayedMatch playedMatch, GameModeCode gameModeCode)
    {
        ArgumentNullException.ThrowIfNull(playedMatch);

        PlayedMatch = playedMatch;
        GameModeCode = gameModeCode;
    }

    public PlayedMatch PlayedMatch { get; }

    public GameModeCode GameModeCode { get; }
}
