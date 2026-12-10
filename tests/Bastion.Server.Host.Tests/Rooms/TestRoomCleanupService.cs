using System;
using System.Threading.Tasks;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Host.Rooms;
using Bastion.Server.Host.Tests.Fakes;
using Xunit;

namespace Bastion.Server.Host.Tests.Rooms;

public sealed class TestRoomCleanupService
{
    private const int DisconnectedAccountId = 7;
    private const int NoCalls = 0;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);

    private readonly FakeNotificationChannelRegistry _channelRegistry = new();
    private readonly FakeRoomKeeper _roomKeeper = new();
    private readonly RoomCleanupService _cleanupService;

    public TestRoomCleanupService()
    {
        var clock = new FixedTimeProvider(_now);
        _cleanupService = new RoomCleanupService(_channelRegistry, _roomKeeper, clock);
    }

    [Fact]
    public async Task StartAsync_AnyRun_ClosesRoomsLeftOpenAtClockTime()
    {
        await _cleanupService.StartAsync(TestContext.Current.CancellationToken);

        Assert.Equal(_now, _roomKeeper.ReceivedCloseNow);
    }

    [Fact]
    public async Task StartAsync_RoomsCannotBeClosed_DoesNotThrow()
    {
        _roomKeeper.CloseFailure = new RoomRepositoryException();

        Exception? exception = await Record.ExceptionAsync(StartAsync);

        Assert.Null(exception);
    }

    [Fact]
    public async Task StartAsync_RoomsCannotBeClosed_StillWatchesDisconnections()
    {
        _roomKeeper.CloseFailure = new RoomRepositoryException();
        await StartAsync();

        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        Assert.Equal(DisconnectedAccountId, _roomKeeper.ReceivedLeavingAccountId);
    }

    [Fact]
    public async Task PlayerDisconnected_Started_EndsInvitationsToPlayer()
    {
        await StartAsync();

        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        Assert.Equal(DisconnectedAccountId, _roomKeeper.ReceivedEndedInviteeAccountId);
    }

    [Fact]
    public async Task PlayerDisconnected_Started_LeavesRoomAtClockTime()
    {
        await StartAsync();

        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        Assert.Equal((DisconnectedAccountId, _now), (_roomKeeper.ReceivedLeavingAccountId, _roomKeeper.ReceivedNow));
    }

    [Fact]
    public async Task PlayerDisconnected_RoomCannotBeClosed_DoesNotThrow()
    {
        _roomKeeper.Failure = new RoomRepositoryException();
        await StartAsync();
        Action raiseDisconnection = () => _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        Exception? exception = Record.Exception(raiseDisconnection);

        Assert.Null(exception);
    }

    [Fact]
    public async Task PlayerDisconnected_Stopped_LeavesNoRoom()
    {
        await StartAsync();
        await _cleanupService.StopAsync(TestContext.Current.CancellationToken);

        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        Assert.Equal(NoCalls, _roomKeeper.LeaveCallCount);
    }

    private Task StartAsync()
    {
        return _cleanupService.StartAsync(TestContext.Current.CancellationToken);
    }
}
