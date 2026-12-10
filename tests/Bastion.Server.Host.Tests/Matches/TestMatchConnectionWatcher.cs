using System;
using System.Threading.Tasks;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Connection;
using Bastion.Server.Host.Matches;
using Bastion.Server.Host.Tests.Fakes;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Host.Tests.Matches;

public sealed class TestMatchConnectionWatcher
{
    private const int DisconnectedAccountId = 7;
    private const int OneScope = 1;
    private const int TwoScopes = 2;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);

    private readonly FakeNotificationChannelRegistry _channelRegistry = new();
    private readonly IMatchConnectionService _connectionService = Substitute.For<IMatchConnectionService>();
    private readonly FakeServiceScopeFactory _scopeFactory;
    private readonly MatchConnectionWatcher _connectionWatcher;

    public TestMatchConnectionWatcher()
    {
        _scopeFactory = FakeServiceScopeFactory.Providing<IMatchConnectionService>(_connectionService);
        var clock = new FixedTimeProvider(_now);
        _connectionWatcher = new MatchConnectionWatcher(_channelRegistry, _scopeFactory, clock);
    }

    [Fact]
    public async Task StartAsync_AnyRun_RecoversMatchesAtClockTime()
    {
        await StartAsync();

        _connectionService.Received(1).RecoverMatchesAfterRestart(_now);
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
        _connectionService.WhenForAnyArgs(service => service.RecoverMatchesAfterRestart(default))
            .Throw(new MatchRepositoryException());

        Exception? exception = await Record.ExceptionAsync(StartAsync);

        Assert.Null(exception);
    }

    [Fact]
    public async Task StartAsync_MatchesCannotBeRecovered_StillWatchesDisconnections()
    {
        _connectionService.WhenForAnyArgs(service => service.RecoverMatchesAfterRestart(default))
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

    private Task StartAsync()
    {
        return _connectionWatcher.StartAsync(TestContext.Current.CancellationToken);
    }
}
