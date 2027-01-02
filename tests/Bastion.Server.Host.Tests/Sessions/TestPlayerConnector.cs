using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Server.Application.Friends.Presence;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Friends;
using Bastion.Server.Host.Sessions;
using Bastion.Server.Host.Tests.Fakes;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Host.Tests.Sessions;

public sealed class TestPlayerConnector
{
    private const int SessionId = 77;
    private const int PlayerAccountId = 4;
    private const int NoListeners = 0;

    private static readonly DateTime _now = new(2026, 12, 29, 18, 0, 0, DateTimeKind.Utc);
    private static readonly PlayerSession _session = new(SessionId, PlayerAccountId);

    private readonly INotificationChannelRegistry _channelRegistry = Substitute.For<INotificationChannelRegistry>();
    private readonly ISessionVerifier _sessionVerifier = Substitute.For<ISessionVerifier>();
    private readonly ISessionChannelCloser _sessionChannelCloser = Substitute.For<ISessionChannelCloser>();
    private readonly IFriendPresenceService _presenceService = Substitute.For<IFriendPresenceService>();
    private readonly FakeNotificationCallback _callback = new();
    private readonly PlayerConnector _connector;

    public TestPlayerConnector()
    {
        _channelRegistry.RegisterChannel(_session, _callback).Returns(true);
        _sessionVerifier.IsSessionOpen(SessionId).Returns(true);
        _connector = new PlayerConnector(_channelRegistry, _sessionVerifier, _sessionChannelCloser, _presenceService);
    }

    [Fact]
    public void Connect_OpenChannel_TellsTheFriends()
    {
        _connector.Connect(_session, _callback);

        _presenceService.Received(1).ReportConnected(PlayerAccountId);
    }

    [Fact]
    public void Connect_ChannelAlreadyClosed_ReportsNoPresence()
    {
        _channelRegistry.RegisterChannel(_session, _callback).Returns(false);

        _connector.Connect(_session, _callback);

        _presenceService.DidNotReceiveWithAnyArgs().ReportConnected(default);
    }

    [Fact]
    public void Connect_OpenSession_KeepsItsChannel()
    {
        _connector.Connect(_session, _callback);

        _sessionChannelCloser.DidNotReceiveWithAnyArgs().CloseSessionChannels(default!);
    }

    [Fact]
    public void Connect_SessionClosedMeanwhile_ThrowsInvalidSessionException()
    {
        _sessionVerifier.IsSessionOpen(SessionId).Returns(false);
        Action connect = () => _connector.Connect(_session, _callback);

        Assert.Throws<InvalidSessionException>(connect);
    }

    [Fact]
    public void Connect_SessionClosedMeanwhile_ClosesItsChannel()
    {
        _sessionVerifier.IsSessionOpen(SessionId).Returns(false);
        Action connect = () => _connector.Connect(_session, _callback);

        _ = Record.Exception(connect);

        _sessionChannelCloser.Received(1).CloseSessionChannels(
            Arg.Is<IReadOnlyCollection<int>>(sessionIds => sessionIds.Single() == SessionId));
    }

    [Fact]
    public void Connect_SessionClosedMeanwhile_LeavesNoListenerInTheRegistry()
    {
        var registry = new NotificationChannelRegistry(
            Substitute.For<IMatchmakingPool>(),
            Substitute.For<IFriendPresenceReporter>(),
            new FixedTimeProvider(_now),
            new InlineTaskScheduler());
        var connector = new PlayerConnector(registry, _sessionVerifier, registry, _presenceService);
        _sessionVerifier.IsSessionOpen(SessionId).Returns(false);
        Action connect = () => connector.Connect(_session, _callback);

        _ = Record.Exception(connect);

        Assert.Equal(NoListeners, registry.CountListeners());
    }

    [Fact]
    public void Connect_SessionClosedMeanwhile_ReportsNoPresence()
    {
        _sessionVerifier.IsSessionOpen(SessionId).Returns(false);
        Action connect = () => _connector.Connect(_session, _callback);

        _ = Record.Exception(connect);

        _presenceService.DidNotReceiveWithAnyArgs().ReportConnected(default);
    }

    [Fact]
    public void Connect_AnySession_RegistersTheChannelBeforeAskingAgain()
    {
        _connector.Connect(_session, _callback);

        Received.InOrder(RegisterAndThenAskAgain);
    }

    [Fact]
    public void Connect_FriendsCannotBeRead_KeepsThePlayerConnected()
    {
        _presenceService
            .When(presenceService => presenceService.ReportConnected(PlayerAccountId))
            .Throw(new FakeDbException());
        Action connect = () => _connector.Connect(_session, _callback);

        Exception? exception = Record.Exception(connect);

        Assert.Null(exception);
    }

    [Fact]
    public void Connect_NullSession_ThrowsArgumentNullException()
    {
        Action connect = () => _connector.Connect(null!, _callback);

        Assert.Throws<ArgumentNullException>("session", connect);
    }

    [Fact]
    public void Connect_NullCallback_ThrowsArgumentNullException()
    {
        Action connect = () => _connector.Connect(_session, null!);

        Assert.Throws<ArgumentNullException>("callback", connect);
    }

    private void RegisterAndThenAskAgain()
    {
        _channelRegistry.RegisterChannel(_session, _callback);
        _sessionVerifier.IsSessionOpen(SessionId);
    }
}
