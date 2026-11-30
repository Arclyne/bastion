using System;
using System.Collections.Generic;
using Bastion.Domain.Matches;

namespace Bastion.Server.Application.PlayedMatches;

public sealed record PlayedMatchFilter
{
    public PlayedMatchFilter(
        int accountId,
        IReadOnlyCollection<byte> gameModeIds,
        IReadOnlyCollection<MatchEndReason> endReasons)
    {
        ArgumentNullException.ThrowIfNull(gameModeIds);
        ArgumentNullException.ThrowIfNull(endReasons);

        AccountId = accountId;
        GameModeIds = gameModeIds;
        EndReasons = endReasons;
    }

    public int AccountId { get; }

    public IReadOnlyCollection<byte> GameModeIds { get; }

    public IReadOnlyCollection<MatchEndReason> EndReasons { get; }
}
