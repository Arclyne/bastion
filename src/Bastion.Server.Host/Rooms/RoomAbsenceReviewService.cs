using System;
using Bastion.Server.Application.Rooms;

namespace Bastion.Server.Host.Rooms;

public sealed class RoomAbsenceReviewService : PeriodicReviewService
{
    private const int ReviewIntervalSeconds = 1;

    private static readonly TimeSpan _reviewInterval = TimeSpan.FromSeconds(ReviewIntervalSeconds);

    private readonly IRoomKeeper _roomKeeper;

    public RoomAbsenceReviewService(IRoomKeeper roomKeeper, TimeProvider timeProvider)
        : base(_reviewInterval, timeProvider)
    {
        ArgumentNullException.ThrowIfNull(roomKeeper);

        _roomKeeper = roomKeeper;
    }

    protected override void Review(DateTime now)
    {
        _roomKeeper.RemoveLostMembers(now);
    }
}
