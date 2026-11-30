namespace Bastion.Client.Networking.Matchmaking;

public sealed record RankedSearchChoice
{
    public RankedSearchChoice(RankedGameMode gameMode, byte clockMinutes)
    {
        GameMode = gameMode;
        ClockMinutes = clockMinutes;
    }

    public RankedGameMode GameMode { get; }

    public byte ClockMinutes { get; }
}
