using System;
using System.Threading.Tasks;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Host.Rooms;
using Bastion.Server.Host.Tests.Fakes;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Host.Tests.Rooms;

public sealed class TestRoomIdlenessReviewService : IDisposable
{
    private const int ReviewMinutes = 1;
    private const string UnexpectedFailureMessage = "The review failed in a way nobody expected.";

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan _reviewInterval = TimeSpan.FromMinutes(ReviewMinutes);

    private readonly IRoomKeeper _roomKeeper = Substitute.For<IRoomKeeper>();
    private readonly ManualTimeProvider _timeProvider = new(_now);
    private readonly RoomIdlenessReviewService _reviewService;

    public TestRoomIdlenessReviewService()
    {
        _reviewService = new RoomIdlenessReviewService(_roomKeeper, _timeProvider);
    }

    public void Dispose()
    {
        _reviewService.Dispose();
    }

    [Fact]
    public async Task StartAsync_TimerTicks_ClosesIdleRoomsAtClockTime()
    {
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_reviewService);

        _roomKeeper.Received(1).CloseIdleRooms(_now);
    }

    [Fact]
    public async Task StartAsync_NoTick_ClosesNothing()
    {
        await StartTimerAsync();

        await HostedServiceStopper.StopAsync(_reviewService);

        _roomKeeper.DidNotReceiveWithAnyArgs().CloseIdleRooms(default);
    }

    [Fact]
    public async Task StartAsync_AnyClock_ReviewsEveryMinute()
    {
        ManualTimer timer = await StartTimerAsync();

        Assert.Equal((_reviewInterval, _reviewInterval), timer.Schedule);
    }

    [Fact]
    public async Task StartAsync_ReviewFailsUnexpectedly_KeepsRunning()
    {
        _roomKeeper
            .WhenForAnyArgs(service => service.CloseIdleRooms(default))
            .Throw(new InvalidOperationException(UnexpectedFailureMessage));
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_reviewService);

        Assert.Equal(TaskStatus.Canceled, _reviewService.ExecuteTask?.Status);
    }

    [Fact]
    public async Task StartAsync_TimerTicks_KeepsReviewingUntilStopped()
    {
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_reviewService);

        Assert.Equal(TaskStatus.Canceled, _reviewService.ExecuteTask?.Status);
    }

    [Fact]
    public async Task StopAsync_Running_DisposesTimer()
    {
        ManualTimer timer = await StartTimerAsync();

        await HostedServiceStopper.StopAsync(_reviewService);

        Assert.True(timer.IsDisposed);
    }

    private async Task<ManualTimer> StartTimerAsync()
    {
        await _reviewService.StartAsync(TestContext.Current.CancellationToken);
        return await _timeProvider.WaitForTimerAsync();
    }
}
