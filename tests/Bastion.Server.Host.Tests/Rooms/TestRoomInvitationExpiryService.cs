using System;
using System.Threading.Tasks;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Host.Rooms;
using Bastion.Server.Host.Tests.Fakes;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Host.Tests.Rooms;

public sealed class TestRoomInvitationExpiryService : IDisposable
{
    private const int ReviewSeconds = 1;
    private const string UnexpectedFailureMessage = "The review failed in a way nobody expected.";

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan _reviewInterval = TimeSpan.FromSeconds(ReviewSeconds);

    private readonly IRoomKeeper _roomKeeper = Substitute.For<IRoomKeeper>();
    private readonly ManualTimeProvider _timeProvider = new(_now);
    private readonly RoomInvitationExpiryService _expiryService;

    public TestRoomInvitationExpiryService()
    {
        _expiryService = new RoomInvitationExpiryService(_roomKeeper, _timeProvider);
    }

    public void Dispose()
    {
        _expiryService.Dispose();
    }

    [Fact]
    public async Task StartAsync_TimerTicks_ExpiresInvitationsAtClockTime()
    {
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_expiryService);

        _roomKeeper.Received(1).ExpireInvitations(_now);
    }

    [Fact]
    public async Task StartAsync_NoTick_ExpiresNothing()
    {
        await StartTimerAsync();

        await HostedServiceStopper.StopAsync(_expiryService);

        _roomKeeper.DidNotReceiveWithAnyArgs().ExpireInvitations(default);
    }

    [Fact]
    public async Task StartAsync_AnyClock_ReviewsEverySecond()
    {
        ManualTimer timer = await StartTimerAsync();

        Assert.Equal((_reviewInterval, _reviewInterval), timer.Schedule);
    }

    [Fact]
    public async Task StartAsync_ReviewFailsUnexpectedly_KeepsRunning()
    {
        _roomKeeper
            .WhenForAnyArgs(service => service.ExpireInvitations(default))
            .Throw(new InvalidOperationException(UnexpectedFailureMessage));
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_expiryService);

        Assert.Equal(TaskStatus.Canceled, _expiryService.ExecuteTask?.Status);
    }

    [Fact]
    public async Task StartAsync_TimerTicks_KeepsReviewingUntilStopped()
    {
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_expiryService);

        Assert.Equal(TaskStatus.Canceled, _expiryService.ExecuteTask?.Status);
    }

    [Fact]
    public async Task StopAsync_Running_DisposesTimer()
    {
        ManualTimer timer = await StartTimerAsync();

        await HostedServiceStopper.StopAsync(_expiryService);

        Assert.True(timer.IsDisposed);
    }

    private async Task<ManualTimer> StartTimerAsync()
    {
        await _expiryService.StartAsync(TestContext.Current.CancellationToken);
        return await _timeProvider.WaitForTimerAsync();
    }
}
