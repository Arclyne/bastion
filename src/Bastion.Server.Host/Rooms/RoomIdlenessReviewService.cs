using System;
using Bastion.Server.Application.Rooms;

namespace Bastion.Server.Host.Rooms;

public sealed class RoomIdlenessReviewService : PeriodicReviewService
{
    private const int ReviewIntervalMinutes = 1;

    private static readonly TimeSpan _reviewInterval = TimeSpan.FromMinutes(ReviewIntervalMinutes);

    private readonly IRoomKeeper _roomKeeper;

    public RoomIdlenessReviewService(IRoomKeeper roomKeeper, TimeProvider timeProvider)
        : base(_reviewInterval, timeProvider)
    {
        ArgumentNullException.ThrowIfNull(roomKeeper);

        _roomKeeper = roomKeeper;
    }

    protected override void Review(DateTime now)
    {
        _roomKeeper.CloseIdleRooms(now);
    }
}
