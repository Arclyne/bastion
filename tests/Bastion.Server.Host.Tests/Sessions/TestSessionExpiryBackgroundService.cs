using System;
using System.Threading.Tasks;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Sessions;
using Bastion.Server.Host.Tests.Fakes;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Host.Tests.Sessions;

public sealed class TestSessionExpiryBackgroundService : IDisposable
{
    private const int ReviewMinutes = 1;
    private const int OneScope = 1;
    private const string UnexpectedFailureMessage = "The review failed in a way nobody expected.";

    private static readonly DateTime _now = new(2026, 12, 29, 18, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan _reviewInterval = TimeSpan.FromMinutes(ReviewMinutes);

    private readonly ISessionExpiryService _expiryService = Substitute.For<ISessionExpiryService>();
    private readonly FakeServiceScopeFactory _scopeFactory;
    private readonly ManualTimeProvider _timeProvider = new(_now);
    private readonly SessionExpiryBackgroundService _expiryBackgroundService;

    public TestSessionExpiryBackgroundService()
    {
        _scopeFactory = FakeServiceScopeFactory.Providing(_expiryService);
        _expiryBackgroundService = new SessionExpiryBackgroundService(_scopeFactory, _timeProvider);
    }

    public static TheoryData<Exception> DatabaseFailures { get; } =
    [
        new ConcurrentChangeException(),
        new DbUpdateException(),
        new FakeDbException(),
    ];

    public void Dispose()
    {
        _expiryBackgroundService.Dispose();
    }

    [Fact]
    public async Task StartAsync_TimerTicks_ClosesExpiredSessionsAtClockTime()
    {
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_expiryBackgroundService);

        _expiryService.Received(1).CloseExpiredSessions(_now);
    }

    [Fact]
    public async Task StartAsync_NoTick_ClosesNoSession()
    {
        await StartTimerAsync();

        await HostedServiceStopper.StopAsync(_expiryBackgroundService);

        _expiryService.DidNotReceiveWithAnyArgs().CloseExpiredSessions(default);
    }

    [Fact]
    public async Task StartAsync_AnyClock_ReviewsEveryMinute()
    {
        ManualTimer timer = await StartTimerAsync();

        Assert.Equal((_reviewInterval, _reviewInterval), timer.Schedule);
    }

    [Fact]
    public async Task StartAsync_TimerTicks_KeepsReviewingUntilStopped()
    {
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_expiryBackgroundService);

        Assert.Equal(TaskStatus.Canceled, _expiryBackgroundService.ExecuteTask?.Status);
    }

    [Fact]
    public async Task StartAsync_ReviewFailsUnexpectedly_KeepsRunning()
    {
        _expiryService.WhenForAnyArgs(service => service.CloseExpiredSessions(default))
            .Throw(new InvalidOperationException(UnexpectedFailureMessage));
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_expiryBackgroundService);

        Assert.Equal(TaskStatus.Canceled, _expiryBackgroundService.ExecuteTask?.Status);
    }

    [Theory]
    [MemberData(nameof(DatabaseFailures), DisableDiscoveryEnumeration = true)]
    public async Task StartAsync_DatabaseFails_KeepsReviewingUntilStopped(Exception failure)
    {
        _expiryService.WhenForAnyArgs(service => service.CloseExpiredSessions(default)).Throw(failure);
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_expiryBackgroundService);

        Assert.Equal(TaskStatus.Canceled, _expiryBackgroundService.ExecuteTask?.Status);
    }

    [Fact]
    public async Task StartAsync_TimerTicks_DisposesItsScope()
    {
        ManualTimer timer = await StartTimerAsync();

        timer.Fire();
        await HostedServiceStopper.StopAsync(_expiryBackgroundService);

        Assert.Equal(OneScope, _scopeFactory.DisposedScopeCount);
    }

    [Fact]
    public async Task StopAsync_Running_DisposesTimer()
    {
        ManualTimer timer = await StartTimerAsync();

        await HostedServiceStopper.StopAsync(_expiryBackgroundService);

        Assert.True(timer.IsDisposed);
    }

    private async Task<ManualTimer> StartTimerAsync()
    {
        await _expiryBackgroundService.StartAsync(TestContext.Current.CancellationToken);
        return await _timeProvider.WaitForTimerAsync();
    }
}
