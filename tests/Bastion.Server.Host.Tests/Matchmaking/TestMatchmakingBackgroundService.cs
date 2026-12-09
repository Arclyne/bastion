using System;
using System.Threading.Tasks;
using Bastion.Server.Host.Matchmaking;
using Bastion.Server.Host.Tests.Fakes;
using Xunit;

namespace Bastion.Server.Host.Tests.Matchmaking;

public sealed class TestMatchmakingBackgroundService : IDisposable
{
    private const int ReviewSeconds = 1;
    private const int NoCalls = 0;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan _reviewInterval = TimeSpan.FromSeconds(ReviewSeconds);

    private readonly FakeMatchmakingDispatcher _matchmakingDispatcher = new();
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

        Assert.Equal(_now, _matchmakingDispatcher.ReceivedNow);
    }

    [Fact]
    public async Task StartAsync_NoTick_ReviewsNoSearch()
    {
        await StartTimerAsync();

        await HostedServiceStopper.StopAsync(_matchmakingService);

        Assert.Equal(NoCalls, _matchmakingDispatcher.ReviewCallCount);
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
