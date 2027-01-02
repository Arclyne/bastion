using System;
using System.Threading.Tasks;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Clock;
using Bastion.Server.Host.Matches;
using Bastion.Server.Host.Tests.Fakes;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Host.Tests.Matches;

public sealed class TestMatchClockBackgroundService : IDisposable
{
    private const int ReviewSeconds = 1;
    private const int OneScope = 1;
    private const string UnexpectedFailureMessage = "The review failed in a way nobody expected.";

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan _reviewInterval = TimeSpan.FromSeconds(ReviewSeconds);

    private readonly IMatchClockService _clockService = Substitute.For<IMatchClockService>();
    private readonly FakeServiceScopeFactory _scopeFactory;
    private readonly ManualTimeProvider _timeProvider = new(_now);
    private readonly MatchClockBackgroundService _clockBackgroundService;

    public TestMatchClockBackgroundService()
    {
        _scopeFactory = FakeServiceScopeFactory.Providing(_clockService);
        _clockBackgroundService = new MatchClockBackgroundService(_scopeFactory, _timeProvider);
    }

    public void Dispose()
    {
        _clockBackgroundService.Dispose();
    }

    [Fact]
    public async Task StartAsync_TimerTicks_ExpiresRunOutClocksAtClockTime()
    {
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_clockBackgroundService);

        _clockService.Received(1).ExpireRunOutClocks(_now);
    }

    [Fact]
    public async Task StartAsync_NoTick_ExpiresNoClock()
    {
        await StartTimerAsync();

        await HostedServiceStopper.StopAsync(_clockBackgroundService);

        _clockService.DidNotReceiveWithAnyArgs().ExpireRunOutClocks(default);
    }

    [Fact]
    public async Task StartAsync_AnyClock_ReviewsEverySecond()
    {
        ManualTimer timer = await StartTimerAsync();

        Assert.Equal((_reviewInterval, _reviewInterval), timer.Schedule);
    }

    [Fact]
    public async Task StartAsync_TimerTicks_KeepsReviewingUntilStopped()
    {
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_clockBackgroundService);

        Assert.Equal(TaskStatus.Canceled, _clockBackgroundService.ExecuteTask?.Status);
    }

    [Fact]
    public async Task StartAsync_TimerTicks_ResolvesAbsencesAtClockTime()
    {
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_clockBackgroundService);

        _clockService.Received(1).ResolveAbsences(_now);
    }

    [Fact]
    public async Task StartAsync_ReviewFailsUnexpectedly_KeepsRunning()
    {
        _clockService.WhenForAnyArgs(service => service.ExpireRunOutClocks(default))
            .Throw(new InvalidOperationException(UnexpectedFailureMessage));
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_clockBackgroundService);

        Assert.Equal(TaskStatus.Canceled, _clockBackgroundService.ExecuteTask?.Status);
    }

    [Fact]
    public async Task StartAsync_ClocksCannotBeReviewed_KeepsReviewingUntilStopped()
    {
        _clockService.WhenForAnyArgs(service => service.ExpireRunOutClocks(default))
            .Throw(new MatchRepositoryException());
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_clockBackgroundService);

        Assert.Equal(TaskStatus.Canceled, _clockBackgroundService.ExecuteTask?.Status);
    }

    [Fact]
    public async Task StartAsync_TimerTicks_DisposesItsScope()
    {
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_clockBackgroundService);

        Assert.Equal(OneScope, _scopeFactory.DisposedScopeCount);
    }

    [Fact]
    public async Task StopAsync_Running_DisposesTimer()
    {
        ManualTimer timer = await StartTimerAsync();

        await HostedServiceStopper.StopAsync(_clockBackgroundService);

        Assert.True(timer.IsDisposed);
    }

    private async Task<ManualTimer> StartTimerAsync()
    {
        await _clockBackgroundService.StartAsync(TestContext.Current.CancellationToken);
        return await _timeProvider.WaitForTimerAsync();
    }
}
