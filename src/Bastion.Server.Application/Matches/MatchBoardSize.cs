using System;
using Bastion.Domain.Common;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;

namespace Bastion.Server.Application.Matches;

public static class MatchBoardSize
{
    public static byte Find(IMatchRepository matchRepository, Match match)
    {
        ArgumentNullException.ThrowIfNull(matchRepository);
        ArgumentNullException.ThrowIfNull(match);

        Lookup<GameMode> foundGameMode = matchRepository.FindGameMode(match.GameModeId);
        if (!foundGameMode.IsFound)
        {
            throw new InvalidOperationException($"The game mode of the match does not exist. MatchId={match.MatchId}");
        }

        GameMode gameMode = foundGameMode.GetValue();
        return gameMode.BoardSize;
    }
}
