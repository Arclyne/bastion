using System;
using Bastion.Domain.GameModes;
using Bastion.Domain.Statistics;

namespace Bastion.Server.Application.Profiles;

public sealed record ModeRecord
{
    public ModeRecord(GameModeCode gameModeCode, ModeStatistic statistic)
    {
        ArgumentNullException.ThrowIfNull(statistic);

        GameModeCode = gameModeCode;
        Statistic = statistic;
    }

    public GameModeCode GameModeCode { get; }

    public ModeStatistic Statistic { get; }
}
