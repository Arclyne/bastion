using System;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;

namespace Bastion.Domain.Matchmaking;

public sealed record SearchChoice
{
    public SearchChoice(GameModeCode gameModeCode, byte clockMinutes)
    {
        GameModeCode = gameModeCode;
        ClockMinutes = clockMinutes;
    }

    public GameModeCode GameModeCode { get; }

    public byte ClockMinutes { get; }

    public bool IsValid()
    {
        return Enum.IsDefined(GameModeCode) && MatchClockPolicy.IsOfferedClock(ClockMinutes);
    }
}
