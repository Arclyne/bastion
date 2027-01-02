using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Matches;
using Bastion.Contracts.Sessions;
using NSubstitute;
using NSubstitute.Core;
using Xunit;

namespace Bastion.Client.Tests.Channels;

public sealed class TestWatchedServiceChannel
{
    private const string SessionToken = "4f1c9a7e-session";
    private const int MatchId = 7;
    private const int ConnectionNumber = 3;
    private const int NewerConnectionNumber = 4;

    private readonly IMatchService _matchService = Substitute.For<IMatchService>();
    private readonly IReconnectionRequester _reconnectionRequester = Substitute.For<IReconnectionRequester>();
    private readonly WatchedServiceChannel<IMatchService> _watchedChannel;

    public TestWatchedServiceChannel()
    {
        var serviceChannel = new FakeServiceChannel<IMatchService>(_matchService);
        _watchedChannel = new WatchedServiceChannel<IMatchService>(serviceChannel, _reconnectionRequester);
        _reconnectionRequester.ConnectionNumber.Returns(ConnectionNumber);
    }

    public static TheoryData<Exception> LostChannelFailures { get; } =
    [
        new EndpointNotFoundException("The server is off."),
        new FaultException<InvalidSessionFault>(new InvalidSessionFault()),
    ];

    public static TheoryData<Exception> OtherFailures { get; } =
    [
        new CommunicationException(),
        new TimeoutException(),
        new FaultException(),
        new FaultException<NotYourTurnFault>(new NotYourTurnFault()),
    ];

    [Fact]
    public void Constructor_NullServiceChannel_ThrowsArgumentNull()
    {
        Func<object> createChannel = () => new WatchedServiceChannel<IMatchService>(null!, _reconnectionRequester);

        Assert.Throws<ArgumentNullException>("serviceChannel", createChannel);
    }

    [Fact]
    public void Constructor_NullReconnectionRequester_ThrowsArgumentNull()
    {
        var serviceChannel = new FakeServiceChannel<IMatchService>(_matchService);
        Func<object> createChannel = () => new WatchedServiceChannel<IMatchService>(serviceChannel, null!);

        Assert.Throws<ArgumentNullException>("reconnectionRequester", createChannel);
    }

    [Fact]
    public void Call_NullAction_ThrowsArgumentNull()
    {
        Action<IMatchService> operation = null!;
        Action call = () => _watchedChannel.Call(operation);

        Assert.Throws<ArgumentNullException>("operation", call);
    }

    [Fact]
    public void Call_NullFunction_ThrowsArgumentNull()
    {
        Func<IMatchService, OngoingMatch> operation = null!;
        Func<object> call = () => _watchedChannel.Call(operation);

        Assert.Throws<ArgumentNullException>("operation", call);
    }

    [Fact]
    public void Call_Answered_ReturnsTheAnswer()
    {
        var ongoingMatch = new OngoingMatch();
        _matchService.FindOngoingMatch(SessionToken).Returns(ongoingMatch);

        OngoingMatch answer = _watchedChannel.Call(service => service.FindOngoingMatch(SessionToken));

        Assert.Same(ongoingMatch, answer);
    }

    [Fact]
    public void Call_Answered_RequestsNoReconnection()
    {
        _watchedChannel.Call(service => service.OfferDraw(SessionToken, MatchId));

        _reconnectionRequester.DidNotReceiveWithAnyArgs().RequestReconnection(ConnectionNumber);
    }

    [Theory]
    [MemberData(nameof(LostChannelFailures))]
    public void Call_ChannelIsUseless_RequestsTheReconnection(Exception failure)
    {
        FailEveryDrawOffer(failure);

        Record.Exception(OfferDraw);

        _reconnectionRequester.Received(1).RequestReconnection(ConnectionNumber);
    }

    [Theory]
    [MemberData(nameof(LostChannelFailures))]
    public void Call_ChannelIsUseless_RethrowsTheFailure(Exception failure)
    {
        FailEveryDrawOffer(failure);

        Exception? thrown = Record.Exception(OfferDraw);

        Assert.Same(failure, thrown);
    }

    [Fact]
    public void Call_ReconnectedDuringTheCall_NamesTheConnectionItStartedWith()
    {
        _matchService
            .When(service => service.OfferDraw(SessionToken, MatchId))
            .Do(RenewConnectionAndFail);

        Record.Exception(OfferDraw);

        _reconnectionRequester.Received(1).RequestReconnection(ConnectionNumber);
    }

    [Theory]
    [MemberData(nameof(OtherFailures))]
    public void Call_OtherFailure_KeepsTheChannel(Exception failure)
    {
        FailEveryDrawOffer(failure);

        Record.Exception(OfferDraw);

        _reconnectionRequester.DidNotReceiveWithAnyArgs().RequestReconnection(ConnectionNumber);
    }

    private void FailEveryDrawOffer(Exception failure)
    {
        _matchService
            .When(service => service.OfferDraw(SessionToken, MatchId))
            .Throw(failure);
    }

    private void RenewConnectionAndFail(CallInfo call)
    {
        _reconnectionRequester.ConnectionNumber.Returns(NewerConnectionNumber);
        throw new EndpointNotFoundException("The server is off.");
    }

    private void OfferDraw()
    {
        _watchedChannel.Call(service => service.OfferDraw(SessionToken, MatchId));
    }
}
