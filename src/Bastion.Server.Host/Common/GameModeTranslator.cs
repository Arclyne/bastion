using System;
using System.Collections.Generic;
using Bastion.Contracts.Leaderboards;
using Bastion.Domain.GameModes;

namespace Bastion.Server.Host.Common;

public static class GameModeTranslator
{
    private const LeaderboardGameMode NoLeaderboardGameMode = (LeaderboardGameMode)(-1);

    private static readonly IReadOnlyDictionary<GameModeCode, LeaderboardGameMode> _leaderboardModesByCode =
        new Dictionary<GameModeCode, LeaderboardGameMode>
        {
            [GameModeCode.Classic] = LeaderboardGameMode.Classic,
            [GameModeCode.FourPlayers] = LeaderboardGameMode.FourPlayers,
            [GameModeCode.Quick] = LeaderboardGameMode.Quick,
        };

    public static LeaderboardGameMode ToLeaderboardGameMode(GameModeCode code)
    {
        LeaderboardGameMode gameMode = _leaderboardModesByCode.GetValueOrDefault(code, NoLeaderboardGameMode);
        if (gameMode == NoLeaderboardGameMode)
        {
            throw new ArgumentOutOfRangeException(nameof(code), code, "Unsupported game mode.");
        }

        return gameMode;
    }
}
