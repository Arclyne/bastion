using System;
using Bastion.Server.Application.Friends;
using Bastion.Server.Host.Friends;
using Bastion.Server.Host.Tests.Fakes;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Bastion.Server.Host.Tests.Friends;

public sealed class TestFriendPresenceReporter
{
    private const int AccountId = 4;
    private const int OneScope = 1;
    private const string ReporterName = "FriendPresenceReporter";

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);

    private readonly FakeFriendPresenceService _presenceService = new();
    private readonly FakeServiceScopeFactory _scopeFactory;
    private readonly FriendPresenceReporter _presenceReporter;

    public TestFriendPresenceReporter()
    {
        _scopeFactory = FakeServiceScopeFactory.Providing<IFriendPresenceService>(_presenceService);
        var clock = new FixedTimeProvider(_now);
        _presenceReporter = new FriendPresenceReporter(_scopeFactory, clock);
    }

    [Fact]
    public void ReportConnected_AnyPlayer_ReportsSamePlayer()
    {
        _presenceReporter.ReportConnected(AccountId);

        Assert.Equal(AccountId, _presenceService.ReceivedConnectedAccountId);
    }

    [Fact]
    public void ReportConnected_AnyPlayer_DisposesItsScope()
    {
        _presenceReporter.ReportConnected(AccountId);

        Assert.Equal(OneScope, _scopeFactory.DisposedScopeCount);
    }

    [Fact]
    public void ReportConnected_PresenceCannotBeSaved_DoesNotThrow()
    {
        _presenceService.Failure = new DbUpdateException();
        Action reportConnected = () => _presenceReporter.ReportConnected(AccountId);

        Exception? exception = Record.Exception(reportConnected);

        Assert.Null(exception);
    }

    [Fact]
    public void ReportConnected_DatabaseCommandFails_DoesNotThrow()
    {
        _presenceService.Failure = new FakeDbException();
        Action reportConnected = () => _presenceReporter.ReportConnected(AccountId);

        Exception? exception = Record.Exception(reportConnected);

        Assert.Null(exception);
    }

    [Fact]
    public void ReportConnected_ServerShuttingDown_DoesNotThrow()
    {
        _presenceService.Failure = new ObjectDisposedException(ReporterName);
        Action reportConnected = () => _presenceReporter.ReportConnected(AccountId);

        Exception? exception = Record.Exception(reportConnected);

        Assert.Null(exception);
    }

    [Fact]
    public void ReportDisconnected_AnyPlayer_ReportsSamePlayerAtClockTime()
    {
        _presenceReporter.ReportDisconnected(AccountId);

        Assert.Equal((AccountId, _now), (_presenceService.ReceivedDisconnectedAccountId, _presenceService.ReceivedNow));
    }

    [Fact]
    public void ReportDisconnected_AnyPlayer_DisposesItsScope()
    {
        _presenceReporter.ReportDisconnected(AccountId);

        Assert.Equal(OneScope, _scopeFactory.DisposedScopeCount);
    }

    [Fact]
    public void ReportDisconnected_PresenceCannotBeSaved_DoesNotThrow()
    {
        _presenceService.Failure = new DbUpdateException();
        Action reportDisconnected = () => _presenceReporter.ReportDisconnected(AccountId);

        Exception? exception = Record.Exception(reportDisconnected);

        Assert.Null(exception);
    }

    [Fact]
    public void ReportDisconnected_DatabaseCommandFails_DoesNotThrow()
    {
        _presenceService.Failure = new FakeDbException();
        Action reportDisconnected = () => _presenceReporter.ReportDisconnected(AccountId);

        Exception? exception = Record.Exception(reportDisconnected);

        Assert.Null(exception);
    }

    [Fact]
    public void ReportDisconnected_ServerShuttingDown_DoesNotThrow()
    {
        _presenceService.Failure = new ObjectDisposedException(ReporterName);
        Action reportDisconnected = () => _presenceReporter.ReportDisconnected(AccountId);

        Exception? exception = Record.Exception(reportDisconnected);

        Assert.Null(exception);
    }
}
