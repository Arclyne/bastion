using System;
using Bastion.Domain.GameModes;

namespace Bastion.Domain.Matchmaking;

public static class MatchmakingPolicy
{
    public const GameModeCode DefaultGameModeCode = GameModeCode.Classic;
    public const byte DefaultClockMinutes = 5;

    private const int DuelPlayerCount = 2;
    private const int FourPlayerCount = 4;
    private const int PresenceCheckMinutes = 15;
    private const int PresenceResponseSeconds = 60;

    public static TimeSpan PresenceCheckInterval { get; } = TimeSpan.FromMinutes(PresenceCheckMinutes);

    public static TimeSpan PresenceResponseWindow { get; } = TimeSpan.FromSeconds(PresenceResponseSeconds);

    public static int GetPlayersPerMatch(GameModeCode gameModeCode)
    {
        return gameModeCode == GameModeCode.FourPlayers ? FourPlayerCount : DuelPlayerCount;
    }
}
