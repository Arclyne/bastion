using System;
using Bastion.Contracts.Sessions;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Sessions;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using Xunit;

namespace Bastion.Server.Host.Tests.Sessions;

public sealed class TestSessionService
{
    private const string SessionToken = "open-session-token";

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);

    private readonly FakeSessionVerifier _sessionVerifier = new();
    private readonly FakeFriendPresenceService _presenceService = new();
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
        _sessionVerifier.Failure = new InvalidSessionException();
        Action subscribe = () => _sessionService.Subscribe(SessionToken);

        _ = Record.Exception(subscribe);

        Assert.Equal((SessionToken, _now), (_sessionVerifier.ReceivedSessionToken, _sessionVerifier.ReceivedNow));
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
        _sessionVerifier.Failure = new InvalidSessionException();

        Action subscribe = () => _sessionService.Subscribe(SessionToken);

        Assert.Throws<FaultException<InvalidSessionFault>>(subscribe);
    }

    [Fact]
    public void Subscribe_DatabaseFailure_ThrowsUntypedFault()
    {
        _sessionVerifier.Failure = new FakeDbException();

        Action subscribe = () => _sessionService.Subscribe(SessionToken);

        Assert.Throws<FaultException>(subscribe);
    }

    [Fact]
    public void Subscribe_DatabaseFailure_KeepsDatabaseMessageOut()
    {
        _sessionVerifier.Failure = new FakeDbException();
        Action subscribe = () => _sessionService.Subscribe(SessionToken);

        Exception? exception = Record.Exception(subscribe);

        Assert.DoesNotContain(FakeDbException.UnreachableDatabaseMessage, exception?.Message);
    }
}
