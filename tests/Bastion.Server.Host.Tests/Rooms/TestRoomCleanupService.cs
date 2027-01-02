using System;
using System.Threading.Tasks;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Host.Rooms;
using Bastion.Server.Host.Tests.Fakes;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bastion.Server.Host.Tests.Rooms;

public sealed class TestRoomCleanupService
{
    private const int DisconnectedAccountId = 7;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);

    private readonly FakeNotificationChannelRegistry _channelRegistry = new();
    private readonly IRoomKeeper _roomKeeper = Substitute.For<IRoomKeeper>();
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

        _roomKeeper.Received(1).CloseRoomsLeftOpen(_now);
    }

    [Fact]
    public async Task StartAsync_RoomsCannotBeClosed_DoesNotThrow()
    {
        _roomKeeper.CloseRoomsLeftOpen(default).ThrowsForAnyArgs(new RoomRepositoryException());

        Exception? exception = await Record.ExceptionAsync(StartAsync);

        Assert.Null(exception);
    }

    [Fact]
    public async Task StartAsync_RoomsCannotBeClosed_StillWatchesDisconnections()
    {
        _roomKeeper.CloseRoomsLeftOpen(default).ThrowsForAnyArgs(new RoomRepositoryException());
        await StartAsync();

        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        _roomKeeper.Received(1).MarkDisconnected(DisconnectedAccountId, Arg.Any<DateTime>());
    }

    [Fact]
    public async Task PlayerDisconnected_Started_EndsInvitationsToPlayer()
    {
        await StartAsync();

        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        _roomKeeper.Received(1).EndInvitationsTo(DisconnectedAccountId);
    }

    [Fact]
    public async Task PlayerDisconnected_ConnectionLost_KeepsTheSeatFromClockTime()
    {
        await StartAsync();

        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        _roomKeeper.Received(1).MarkDisconnected(DisconnectedAccountId, _now);
    }

    [Fact]
    public async Task PlayerDisconnected_ConnectionLost_DoesNotLeaveTheRoom()
    {
        await StartAsync();

        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        _roomKeeper.DidNotReceiveWithAnyArgs().Leave(default, default);
    }

    [Fact]
    public async Task PlayerDisconnected_SessionClosed_DoesNotKeepTheSeat()
    {
        await StartAsync();

        _channelRegistry.RaiseSessionClosed(DisconnectedAccountId);

        _roomKeeper.DidNotReceiveWithAnyArgs().MarkDisconnected(default, default);
    }

    [Fact]
    public async Task PlayerDisconnected_SessionClosed_LeavesRoomAtClockTime()
    {
        await StartAsync();

        _channelRegistry.RaiseSessionClosed(DisconnectedAccountId);

        _roomKeeper.Received(1).Leave(DisconnectedAccountId, _now);
    }

    [Fact]
    public async Task PlayerDisconnected_OtherDeviceConnected_KeepsInvitations()
    {
        await StartAsync();

        _channelRegistry.RaisePlayingDeviceDisconnected(DisconnectedAccountId);

        _roomKeeper.DidNotReceiveWithAnyArgs().EndInvitationsTo(default);
    }

    [Fact]
    public async Task PlayerDisconnected_OtherDeviceConnected_KeepsTheSeatForAWhile()
    {
        await StartAsync();

        _channelRegistry.RaisePlayingDeviceDisconnected(DisconnectedAccountId);

        _roomKeeper.Received(1).MarkDisconnected(DisconnectedAccountId, _now);
    }

    [Fact]
    public async Task PlayerDisconnected_RoomCannotBeClosed_DoesNotThrow()
    {
        _roomKeeper.WhenForAnyArgs(keeper => keeper.Leave(default, default)).Throw(new RoomRepositoryException());
        await StartAsync();
        Action raiseDisconnection = () => _channelRegistry.RaiseSessionClosed(DisconnectedAccountId);

        Exception? exception = Record.Exception(raiseDisconnection);

        Assert.Null(exception);
    }

    [Fact]
    public async Task PlayerDisconnected_Stopped_LeavesNoRoom()
    {
        await StartAsync();
        await _cleanupService.StopAsync(TestContext.Current.CancellationToken);

        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        _roomKeeper.DidNotReceiveWithAnyArgs().MarkDisconnected(default, default);
    }

    private Task StartAsync()
    {
        return _cleanupService.StartAsync(TestContext.Current.CancellationToken);
    }
}
