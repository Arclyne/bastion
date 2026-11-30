using System;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Moderation;
using Bastion.Server.Application.Rooms;

namespace Bastion.Server.Host.Reports;

public sealed record SanctionFollowUp
{
    public SanctionFollowUp(
        IRoomKeeper roomKeeper,
        IMatchmakingQueue matchmakingQueue,
        ISanctionNotifier sanctionNotifier)
    {
        ArgumentNullException.ThrowIfNull(roomKeeper);
        ArgumentNullException.ThrowIfNull(matchmakingQueue);
        ArgumentNullException.ThrowIfNull(sanctionNotifier);

        RoomKeeper = roomKeeper;
        MatchmakingQueue = matchmakingQueue;
        SanctionNotifier = sanctionNotifier;
    }

    public IRoomKeeper RoomKeeper { get; }

    public IMatchmakingQueue MatchmakingQueue { get; }

    public ISanctionNotifier SanctionNotifier { get; }
}
