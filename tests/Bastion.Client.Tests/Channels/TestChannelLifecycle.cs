using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Sessions;
using Xunit;

namespace Bastion.Client.Tests.Channels;

public sealed class TestChannelLifecycle
{
    private const string SessionToken = "4f1c9a7e-session";
    private const int CloseTimeoutSeconds = 5;

    private readonly FakeSessionChannel _channel = new();

    public static TheoryData<Exception> CallFailures =>
    [
        new CommunicationException(),
        new TimeoutException(),
        new FaultException(),
        new InvalidOperationException(),
    ];

    public static TheoryData<Exception> CloseFailures =>
    [
        new CommunicationException(),
        new TimeoutException(),
    ];

    [Fact]
    public void CreateBinding_Any_GivesTheCloseFiveSeconds()
    {
        var expectedCloseTimeout = TimeSpan.FromSeconds(CloseTimeoutSeconds);

        NetTcpBinding binding = ChannelLifecycle.CreateBinding();

        Assert.Equal(expectedCloseTimeout, binding.CloseTimeout);
    }

    [Fact]
    public void CreateLargeMessageBinding_Any_GivesTheCloseFiveSeconds()
    {
        var expectedCloseTimeout = TimeSpan.FromSeconds(CloseTimeoutSeconds);

        NetTcpBinding binding = ChannelLifecycle.CreateLargeMessageBinding();

        Assert.Equal(expectedCloseTimeout, binding.CloseTimeout);
    }

    [Fact]
    public void CallAndClose_NullChannel_ThrowsArgumentNull()
    {
        Func<ISessionService, string?> subscribe = Subscribe;
        Action callAndClose = () => ChannelLifecycle.CallAndClose<ISessionService, string?>(null!, subscribe);

        Assert.Throws<ArgumentNullException>("channel", callAndClose);
    }

    [Fact]
    public void CallAndClose_NullOperation_ThrowsArgumentNull()
    {
        Action callAndClose = () => ChannelLifecycle.CallAndClose<ISessionService, string?>(_channel, null!);

        Assert.Throws<ArgumentNullException>("operation", callAndClose);
    }

    [Fact]
    public void CallAndClose_Answered_ReturnsTheResultAndClosesTheChannel()
    {
        Func<ISessionService, string?> subscribe = Subscribe;

        string? result = ChannelLifecycle.CallAndClose(_channel, subscribe);

        Assert.Equal(SessionToken, result);
        Assert.True(_channel.IsClosed);
        Assert.False(_channel.IsAborted);
    }

    [Theory]
    [MemberData(nameof(CallFailures))]
    public void CallAndClose_CallFailed_AbortsTheChannelAndRethrows(Exception failure)
    {
        _channel.Failure = failure;
        Func<ISessionService, string?> subscribe = Subscribe;
        Action callAndClose = () => ChannelLifecycle.CallAndClose(_channel, subscribe);

        Exception thrown = Assert.ThrowsAny<Exception>(callAndClose);

        Assert.Same(failure, thrown);
        Assert.True(_channel.IsAborted);
        Assert.False(_channel.IsClosed);
    }

    [Theory]
    [MemberData(nameof(CloseFailures))]
    public void CallAndClose_CloseFailedAfterAnswer_ReturnsTheResultAndAbortsTheChannel(Exception closeFailure)
    {
        _channel.CloseFailure = closeFailure;
        Func<ISessionService, string?> subscribe = Subscribe;

        string? result = ChannelLifecycle.CallAndClose(_channel, subscribe);

        Assert.Equal(SessionToken, result);
        Assert.True(_channel.IsAborted);
    }

    private static string? Subscribe(ISessionService channel)
    {
        channel.Subscribe(SessionToken);
        var fakeChannel = (FakeSessionChannel)channel;
        return fakeChannel.ReceivedSessionToken;
    }
}
