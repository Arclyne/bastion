using System;
using System.Threading.Tasks;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Matches.Connection;
using Bastion.Server.Host.Matches;
using Bastion.Server.Host.Tests.Fakes;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Host.Tests.Matches;

public sealed class TestMatchConnectionWatcher : IDisposable
{
    private const int DisconnectedAccountId = 7;
    private const int OneScope = 1;
    private const int TwoScopes = 2;
    private const int TwoCalls = 2;
    private const string IncidentId = "incident";

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);

    private readonly FakeNotificationChannelRegistry _channelRegistry = new();
    private readonly IMatchConnectionService _connectionService = Substitute.For<IMatchConnectionService>();
    private readonly FakeServiceScopeFactory _scopeFactory;
    private readonly ManualTimeProvider _timeProvider = new(_now);
    private readonly MatchConnectionWatcher _connectionWatcher;

    public TestMatchConnectionWatcher()
    {
        _scopeFactory = FakeServiceScopeFactory.Providing(_connectionService);
        _connectionWatcher = new MatchConnectionWatcher(_channelRegistry, _scopeFactory, _timeProvider);
    }

    public void Dispose()
    {
        _connectionWatcher.Dispose();
    }

    [Fact]
    public async Task StartAsync_AnyRun_RecoversMatchesAtClockTime()
    {
        await StartAsync();

        _connectionService.Received(1).RecoverMatchesAfterRestart(_now, _now);
    }

    [Fact]
    public async Task StartAsync_AnyRun_DisposesRecoveryScope()
    {
        await StartAsync();

        Assert.Equal(OneScope, _scopeFactory.DisposedScopeCount);
    }

    [Fact]
    public async Task StartAsync_MatchesCannotBeRecovered_DoesNotThrow()
    {
        _connectionService.WhenForAnyArgs(service => service.RecoverMatchesAfterRestart(default, default))
            .Throw(new MatchRepositoryException());

        Exception? exception = await Record.ExceptionAsync(StartAsync);

        Assert.Null(exception);
    }

    [Fact]
    public async Task StartAsync_MatchesCannotBeRecovered_StillWatchesDisconnections()
    {
        _connectionService.WhenForAnyArgs(service => service.RecoverMatchesAfterRestart(default, default))
            .Throw(new MatchRepositoryException());
        await StartAsync();

        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        _connectionService.Received(1).MarkDisconnected(DisconnectedAccountId, Arg.Any<DateTime>());
    }

    [Fact]
    public async Task PlayerDisconnected_Started_MarksPlayerDisconnectedAtClockTime()
    {
        await StartAsync();

        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        _connectionService.Received(1).MarkDisconnected(DisconnectedAccountId, _now);
    }

    [Fact]
    public async Task PlayerDisconnected_Started_DisposesItsScope()
    {
        await StartAsync();

        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        Assert.Equal(TwoScopes, _scopeFactory.DisposedScopeCount);
    }

    [Fact]
    public async Task PlayerDisconnected_DisconnectionCannotBeSaved_DoesNotThrow()
    {
        _connectionService.WhenForAnyArgs(service => service.MarkDisconnected(default, default))
            .Throw(new MatchRepositoryException());
        await StartAsync();
        Action raiseDisconnection = () => _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        Exception? exception = Record.Exception(raiseDisconnection);

        Assert.Null(exception);
    }

    [Fact]
    public async Task PlayerDisconnected_Stopped_MarksNobody()
    {
        await StartAsync();
        await _connectionWatcher.StopAsync(TestContext.Current.CancellationToken);

        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        _connectionService.DidNotReceiveWithAnyArgs().MarkDisconnected(default, default);
    }

    [Fact]
    public async Task Review_MatchesCouldNotBeRecovered_TriesAgain()
    {
        FailToRecoverOnce();
        await StartAsync();

        await ReviewOnceAsync();

        _connectionService.Received(TwoCalls).RecoverMatchesAfterRestart(_now, _now);
    }

    [Fact]
    public async Task Review_MatchesCouldNotBeRecovered_RemembersWhenTheServerStarted()
    {
        FailToRecoverOnce();
        await StartAsync();
        DateTime aSecondLater = _now.AddSeconds(1);
        _timeProvider.UtcNow = aSecondLater;

        await ReviewOnceAsync();

        _connectionService.Received(1).RecoverMatchesAfterRestart(_now, aSecondLater);
    }

    [Fact]
    public async Task Review_MatchesRecovered_RecoversThemOnlyOnce()
    {
        await StartAsync();

        await ReviewOnceAsync();

        _connectionService.Received(1).RecoverMatchesAfterRestart(_now, _now);
    }

    [Fact]
    public async Task Review_DisconnectionCouldNotBeSaved_TriesAgain()
    {
        FailToMarkOnce(new MatchRepositoryException());
        await StartAsync();
        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        await ReviewOnceAsync();

        _connectionService.Received(TwoCalls).MarkDisconnected(DisconnectedAccountId, _now);
    }

    [Fact]
    public async Task Review_DisconnectionSavedOnTheSecondTry_LeavesItAlone()
    {
        FailToMarkOnce(new MatchRepositoryException());
        await StartAsync();
        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);
        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        await ReviewOnceAsync();

        _connectionService.Received(TwoCalls).MarkDisconnected(DisconnectedAccountId, _now);
    }

    [Fact]
    public async Task Review_DisconnectionSaved_MarksItOnlyOnce()
    {
        await StartAsync();
        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        await ReviewOnceAsync();

        _connectionService.Received(1).MarkDisconnected(DisconnectedAccountId, _now);
    }

    [Fact]
    public async Task PlayerDisconnected_MatchClosing_DoesNotThrow()
    {
        FailToMarkOnce(new MatchClosurePendingException(IncidentId));
        await StartAsync();
        Action raiseDisconnection = () => _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        Exception? exception = Record.Exception(raiseDisconnection);

        Assert.Null(exception);
    }

    [Fact]
    public async Task Review_MatchWasClosing_LeavesTheDisconnectionAlone()
    {
        FailToMarkOnce(new MatchClosurePendingException(IncidentId));
        await StartAsync();
        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        await ReviewOnceAsync();

        _connectionService.Received(1).MarkDisconnected(DisconnectedAccountId, _now);
    }

    [Fact]
    public async Task Review_MatchClosedBeforeTheSecondTry_LeavesTheDisconnectionAlone()
    {
        _connectionService.When(service => service.MarkDisconnected(DisconnectedAccountId, _now))
            .Do(Callback.FirstThrow(new MatchRepositoryException())
                .ThenThrow(new MatchClosurePendingException(IncidentId)));
        await StartAsync();
        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);
        _channelRegistry.RaisePlayerDisconnected(DisconnectedAccountId);

        await ReviewOnceAsync();

        _connectionService.Received(TwoCalls).MarkDisconnected(DisconnectedAccountId, _now);
    }

    private void FailToRecoverOnce()
    {
        _connectionService.When(service => service.RecoverMatchesAfterRestart(_now, _now))
            .Do(Callback.FirstThrow(new MatchRepositoryException()));
    }

    private void FailToMarkOnce(Exception failure)
    {
        _connectionService.When(service => service.MarkDisconnected(DisconnectedAccountId, _now))
            .Do(Callback.FirstThrow(failure));
    }

    private async Task ReviewOnceAsync()
    {
        ManualTimer timer = await _timeProvider.WaitForTimerAsync();
        timer.Fire();
        await HostedServiceStopper.StopAsync(_connectionWatcher);
    }

    private Task StartAsync()
    {
        return _connectionWatcher.StartAsync(TestContext.Current.CancellationToken);
    }
}
