using System;
using System.Collections.Generic;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;

namespace Bastion.Server.Application.PlayedMatches;

public sealed record PlayedMatchSelection
{
    public PlayedMatchSelection(
        IReadOnlyCollection<GameModeCode> gameModes,
        IReadOnlyCollection<MatchEndReason> endReasons,
        int pageIndex)
    {
        ArgumentNullException.ThrowIfNull(gameModes);
        ArgumentNullException.ThrowIfNull(endReasons);
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);

        GameModes = gameModes;
        EndReasons = endReasons;
        PageIndex = pageIndex;
    }

    public IReadOnlyCollection<GameModeCode> GameModes { get; }

    public IReadOnlyCollection<MatchEndReason> EndReasons { get; }

    public int PageIndex { get; }
}
