using System;
using Bastion.Server.Application.Friends;
using Bastion.Server.Host.Friends;
using Bastion.Server.Host.Tests.Fakes;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Host.Tests.Friends;

public sealed class TestFriendPresenceReporter
{
    private const int AccountId = 4;
    private const int OneScope = 1;
    private const string ReporterName = "FriendPresenceReporter";

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);

    private readonly IFriendPresenceService _presenceService = Substitute.For<IFriendPresenceService>();
    private readonly FakeServiceScopeFactory _scopeFactory;
    private readonly FriendPresenceReporter _presenceReporter;

    public TestFriendPresenceReporter()
    {
        _scopeFactory = FakeServiceScopeFactory.Providing<IFriendPresenceService>(_presenceService);
        var clock = new FixedTimeProvider(_now);
        _presenceReporter = new FriendPresenceReporter(_scopeFactory, clock);
    }

    [Fact]
    public void ReportDisconnected_AnyPlayer_ReportsSamePlayerAtClockTime()
    {
        _presenceReporter.ReportDisconnected(AccountId);

        _presenceService.Received(1).ReportDisconnected(AccountId, _now);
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
        _presenceService
            .WhenForAnyArgs(service => service.ReportDisconnected(default, default))
            .Throw(new DbUpdateException());
        Action reportDisconnected = () => _presenceReporter.ReportDisconnected(AccountId);

        Exception? exception = Record.Exception(reportDisconnected);

        Assert.Null(exception);
    }

    [Fact]
    public void ReportDisconnected_DatabaseCommandFails_DoesNotThrow()
    {
        _presenceService
            .WhenForAnyArgs(service => service.ReportDisconnected(default, default))
            .Throw(new FakeDbException());
        Action reportDisconnected = () => _presenceReporter.ReportDisconnected(AccountId);

        Exception? exception = Record.Exception(reportDisconnected);

        Assert.Null(exception);
    }

    [Fact]
    public void ReportDisconnected_ServerShuttingDown_DoesNotThrow()
    {
        _presenceService
            .WhenForAnyArgs(service => service.ReportDisconnected(default, default))
            .Throw(new ObjectDisposedException(ReporterName));
        Action reportDisconnected = () => _presenceReporter.ReportDisconnected(AccountId);

        Exception? exception = Record.Exception(reportDisconnected);

        Assert.Null(exception);
    }
}
