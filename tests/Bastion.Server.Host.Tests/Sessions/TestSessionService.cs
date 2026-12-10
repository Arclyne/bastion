using System;
using Bastion.Contracts.Sessions;
using Bastion.Server.Application.Friends.Presence;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Sessions;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bastion.Server.Host.Tests.Sessions;

public sealed class TestSessionService
{
    private const string SessionToken = "open-session-token";

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);

    private readonly ISessionVerifier _sessionVerifier = Substitute.For<ISessionVerifier>();
    private readonly IFriendPresenceService _presenceService = Substitute.For<IFriendPresenceService>();
    private readonly FakeNotificationChannelRegistry _channelRegistry = new();
    private readonly SessionService _sessionService;

    public TestSessionService()
    {
        var clock = new FixedTimeProvider(_now);
        _sessionService = new SessionService(_sessionVerifier, _presenceService, _channelRegistry, clock);
    }

    [Fact]
    public void KeepAlive_AnyCall_ThrowsNothing()
    {
        Action keepAlive = _sessionService.KeepAlive;

        Exception? exception = Record.Exception(keepAlive);

        Assert.Null(exception);
    }

    [Fact]
    public void Subscribe_SessionToken_AsksVerifierWithSameTokenAndClockTime()
    {
        _sessionVerifier.Verify(default!, default).ThrowsForAnyArgs(new InvalidSessionException());
        Action subscribe = () => _sessionService.Subscribe(SessionToken);

        _ = Record.Exception(subscribe);

        _sessionVerifier.Received(1).Verify(SessionToken, _now);
    }

    [Fact]
    public void Subscribe_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action subscribe = () => _sessionService.Subscribe(null);

        Assert.Throws<FaultException<InvalidSessionFault>>(subscribe);
    }

    [Fact]
    public void Subscribe_InvalidSession_ThrowsInvalidSessionFault()
    {
        _sessionVerifier.Verify(default!, default).ThrowsForAnyArgs(new InvalidSessionException());

        Action subscribe = () => _sessionService.Subscribe(SessionToken);

        Assert.Throws<FaultException<InvalidSessionFault>>(subscribe);
    }

    [Fact]
    public void Subscribe_DatabaseFailure_LeavesFailureToFaultHandler()
    {
        _sessionVerifier.Verify(default!, default).ThrowsForAnyArgs(new FakeDbException());

        Action subscribe = () => _sessionService.Subscribe(SessionToken);

        Assert.Throws<FakeDbException>(subscribe);
    }
}
