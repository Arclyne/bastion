using System;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Server.Application.Rooms;
using Microsoft.Extensions.Hosting;

namespace Bastion.Server.Host.Rooms;

/// <inheritdoc/>
public sealed class RoomInvitationExpiryService : BackgroundService
{
    private const int ReviewIntervalSeconds = 1;

    private static readonly TimeSpan _reviewInterval = TimeSpan.FromSeconds(ReviewIntervalSeconds);

    private readonly IRoomKeeper _roomKeeper;
    private readonly TimeProvider _timeProvider;

    public RoomInvitationExpiryService(IRoomKeeper roomKeeper, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(roomKeeper);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _roomKeeper = roomKeeper;
        _timeProvider = timeProvider;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_reviewInterval, _timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            DateTime now = _timeProvider.GetUtcNow().UtcDateTime;
            _roomKeeper.ExpireInvitations(now);
        }
    }
}
