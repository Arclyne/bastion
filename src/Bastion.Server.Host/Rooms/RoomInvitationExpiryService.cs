using System;
using Bastion.Server.Application.Rooms;

namespace Bastion.Server.Host.Rooms;

/// <inheritdoc/>
public sealed class RoomInvitationExpiryService : PeriodicReviewService
{
    private const int ReviewIntervalSeconds = 1;

    private static readonly TimeSpan _reviewInterval = TimeSpan.FromSeconds(ReviewIntervalSeconds);

    private readonly IRoomKeeper _roomKeeper;

    public RoomInvitationExpiryService(IRoomKeeper roomKeeper, TimeProvider timeProvider)
        : base(_reviewInterval, timeProvider)
    {
        ArgumentNullException.ThrowIfNull(roomKeeper);

        _roomKeeper = roomKeeper;
    }

    protected override void Review(DateTime now)
    {
        _roomKeeper.ExpireInvitations(now);
    }
}
