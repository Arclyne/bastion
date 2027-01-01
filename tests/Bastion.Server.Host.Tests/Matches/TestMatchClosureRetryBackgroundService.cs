using System;
using System.Threading.Tasks;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Host.Matches;
using Bastion.Server.Host.Tests.Fakes;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Host.Tests.Matches;

public sealed class TestMatchClosureRetryBackgroundService : IDisposable
{
    private const int ReviewSeconds = 1;
    private const string UnexpectedFailureMessage = "The review failed in a way nobody expected.";
    private const int OneScope = 1;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan _reviewInterval = TimeSpan.FromSeconds(ReviewSeconds);

    private readonly IMatchClosureRetryService _retryService = Substitute.For<IMatchClosureRetryService>();
    private readonly FakeServiceScopeFactory _scopeFactory;
    private readonly ManualTimeProvider _timeProvider = new(_now);
    private readonly MatchClosureRetryBackgroundService _retryBackgroundService;

    public TestMatchClosureRetryBackgroundService()
    {
        _scopeFactory = FakeServiceScopeFactory.Providing(_retryService);
        _retryBackgroundService = new MatchClosureRetryBackgroundService(_scopeFactory, _timeProvider);
    }

    public void Dispose()
    {
        _retryBackgroundService.Dispose();
    }

    [Fact]
    public async Task StartAsync_TimerTicks_RetriesDueClosuresAtClockTime()
    {
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_retryBackgroundService);

        _retryService.Received(1).RetryDueClosures(_now);
    }

    [Fact]
    public async Task StartAsync_NoTick_RetriesNoClosure()
    {
        await StartTimerAsync();

        await HostedServiceStopper.StopAsync(_retryBackgroundService);

        _retryService.DidNotReceiveWithAnyArgs().RetryDueClosures(default);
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
        _retryService
            .WhenForAnyArgs(service => service.RetryDueClosures(default))
            .Throw(new InvalidOperationException(UnexpectedFailureMessage));
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_retryBackgroundService);

        Assert.Equal(TaskStatus.Canceled, _retryBackgroundService.ExecuteTask?.Status);
    }

    [Fact]
    public async Task StartAsync_TimerTicks_KeepsReviewingUntilStopped()
    {
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_retryBackgroundService);

        Assert.Equal(TaskStatus.Canceled, _retryBackgroundService.ExecuteTask?.Status);
    }

    [Fact]
    public async Task StartAsync_TimerTicks_DisposesItsScope()
    {
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_retryBackgroundService);

        Assert.Equal(OneScope, _scopeFactory.DisposedScopeCount);
    }

    [Fact]
    public async Task StopAsync_Running_DisposesTimer()
    {
        ManualTimer timer = await StartTimerAsync();

        await HostedServiceStopper.StopAsync(_retryBackgroundService);

        Assert.True(timer.IsDisposed);
    }

    private async Task<ManualTimer> StartTimerAsync()
    {
        await _retryBackgroundService.StartAsync(TestContext.Current.CancellationToken);
        return await _timeProvider.WaitForTimerAsync();
    }
}
