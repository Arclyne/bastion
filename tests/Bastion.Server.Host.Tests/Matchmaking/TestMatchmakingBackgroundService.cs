using System;
using System.Threading.Tasks;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Host.Matchmaking;
using Bastion.Server.Host.Tests.Fakes;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Host.Tests.Matchmaking;

public sealed class TestMatchmakingBackgroundService : IDisposable
{
    private const int ReviewSeconds = 1;
    private const string UnexpectedFailureMessage = "The review failed in a way nobody expected.";

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan _reviewInterval = TimeSpan.FromSeconds(ReviewSeconds);

    private readonly IMatchmakingDispatcher _matchmakingDispatcher = Substitute.For<IMatchmakingDispatcher>();
    private readonly ManualTimeProvider _timeProvider = new(_now);
    private readonly MatchmakingBackgroundService _matchmakingService;

    public TestMatchmakingBackgroundService()
    {
        _matchmakingService = new MatchmakingBackgroundService(_matchmakingDispatcher, _timeProvider);
    }

    public void Dispose()
    {
        _matchmakingService.Dispose();
    }

    [Fact]
    public async Task StartAsync_TimerTicks_ReviewsSearchesAtClockTime()
    {
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_matchmakingService);

        _matchmakingDispatcher.Received(1).ReviewAndNotify(_now);
    }

    [Fact]
    public async Task StartAsync_NoTick_ReviewsNoSearch()
    {
        await StartTimerAsync();

        await HostedServiceStopper.StopAsync(_matchmakingService);

        _matchmakingDispatcher.DidNotReceiveWithAnyArgs().ReviewAndNotify(default);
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
        await HostedServiceStopper.StopAsync(_matchmakingService);

        Assert.Equal(TaskStatus.Canceled, _matchmakingService.ExecuteTask?.Status);
    }

    [Fact]
    public async Task StartAsync_ReviewFailsUnexpectedly_KeepsRunning()
    {
        _matchmakingDispatcher
            .WhenForAnyArgs(dispatcher => dispatcher.ReviewAndNotify(default))
            .Throw(new InvalidOperationException(UnexpectedFailureMessage));
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_matchmakingService);

        Assert.Equal(TaskStatus.Canceled, _matchmakingService.ExecuteTask?.Status);
    }

    [Fact]
    public async Task StopAsync_Running_DisposesTimer()
    {
        ManualTimer timer = await StartTimerAsync();

        await HostedServiceStopper.StopAsync(_matchmakingService);

        Assert.True(timer.IsDisposed);
    }

    private async Task<ManualTimer> StartTimerAsync()
    {
        await _matchmakingService.StartAsync(TestContext.Current.CancellationToken);
        return await _timeProvider.WaitForTimerAsync();
    }
}
