using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Networking.Notifications.Matchmaking;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Matchmaking;
using NSubstitute;
using Xunit;

namespace Bastion.Client.Tests.Matchmaking;

public sealed class TestMatchmakingClient
{
    private const string SessionToken = "session-token";
    private const byte TenMinutes = 10;
    private const SearchRejectionReason UnknownReason = (SearchRejectionReason)99;
    private const RankedGameMode UnknownGameMode = (RankedGameMode)99;
    private const int MatchId = 42;
    private const int ResponseSeconds = 15;

    private static readonly RankedSearchChoice _fourPlayersChoice =
        new(RankedGameMode.FourPlayers, TenMinutes);

    private readonly IMatchmakingService _service = Substitute.For<IMatchmakingService>();
    private readonly FakeNotificationClient _notificationClient = new();
    private readonly MatchmakingClient _matchmakingClient;
    private EventArgs? _receivedEventArgs;

    public TestMatchmakingClient()
    {
        var channel = new FakeServiceChannel<IMatchmakingService>(_service);
        _matchmakingClient = new MatchmakingClient(channel, _notificationClient);
    }

    public static TheoryData<RankedGameMode> GameModes => EnumTheoryData.ListAllValues<RankedGameMode>();

    public static TheoryData<SearchRejectionReason, SearchRejection> RejectionPairs => new()
    {
        { SearchRejectionReason.NotificationsUnavailable, SearchRejection.NotificationsUnavailable },
        { SearchRejectionReason.UnfinishedMatch, SearchRejection.UnfinishedMatch },
        { SearchRejectionReason.InRoom, SearchRejection.InRoom },
        { SearchRejectionReason.GuestAccount, SearchRejection.GuestAccount },
        { SearchRejectionReason.InvalidOptions, SearchRejection.InvalidChoice },
    };

    [Theory]
    [MemberData(nameof(RejectionPairs))]
    public void StartSearch_RejectedFault_ThrowsMatchingRejection(SearchRejectionReason reason, SearchRejection expected)
    {
        var fault = new SearchRejectedFault { Reason = reason };
        _service
            .WhenForAnyArgs(service => service.StartSearch(default, default))
            .Throw(new FaultException<SearchRejectedFault>(fault));
        Action startSearch = () => _matchmakingClient.StartSearch(SessionToken, _fourPlayersChoice);

        Exception? exception = Record.Exception(startSearch);

        var rejected = exception as SearchRejectedException;
        Assert.Equal(expected, rejected?.Rejection);
    }

    [Fact]
    public void StartSearch_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new SearchRejectedFault { Reason = UnknownReason };
        _service
            .WhenForAnyArgs(service => service.StartSearch(default, default))
            .Throw(new FaultException<SearchRejectedFault>(fault));

        Action startSearch = () => _matchmakingClient.StartSearch(SessionToken, _fourPlayersChoice);

        Assert.Throws<ArgumentOutOfRangeException>(startSearch);
    }

    [Fact]
    public void StartSearch_FourPlayersChoice_SendsModeAndClock()
    {
        _matchmakingClient.StartSearch(SessionToken, _fourPlayersChoice);

        _service.Received(1).StartSearch(
            Arg.Any<string>(),
            Arg.Is<SearchOptions>(options =>
                options.GameMode == SearchGameMode.FourPlayers && options.ClockMinutes == TenMinutes));
    }

    [Theory]
    [MemberData(nameof(GameModes))]
    public void StartSearch_AnyGameMode_SendsSameGameMode(RankedGameMode gameMode)
    {
        var choice = new RankedSearchChoice(gameMode, TenMinutes);

        _matchmakingClient.StartSearch(SessionToken, choice);

        _service.Received(1).StartSearch(
            Arg.Any<string>(),
            Arg.Is<SearchOptions>(options => options.GameMode.ToString() == gameMode.ToString()));
    }

    [Fact]
    public void StartSearch_UnknownGameMode_ThrowsArgumentOutOfRangeException()
    {
        var choice = new RankedSearchChoice(UnknownGameMode, TenMinutes);

        Action startSearch = () => _matchmakingClient.StartSearch(SessionToken, choice);

        Assert.Throws<ArgumentOutOfRangeException>(startSearch);
    }

    [Fact]
    public void StartSearch_NullSessionToken_ThrowsArgumentNullException()
    {
        Action startSearch = () => _matchmakingClient.StartSearch(null!, _fourPlayersChoice);

        Assert.Throws<ArgumentNullException>("sessionToken", startSearch);
    }

    [Fact]
    public void StartSearch_NullChoice_ThrowsArgumentNullException()
    {
        Action startSearch = () => _matchmakingClient.StartSearch(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("choice", startSearch);
    }

    [Fact]
    public void StartSearch_AnyChoice_SendsTheToken()
    {
        _matchmakingClient.StartSearch(SessionToken, _fourPlayersChoice);

        _service.Received(1).StartSearch(SessionToken, Arg.Any<SearchOptions>());
    }

    [Fact]
    public void StartSearch_UntypedFault_ThrowsServerErrorException()
    {
        _service.WhenForAnyArgs(service => service.StartSearch(default, default)).Throw(new FaultException());

        Action startSearch = () => _matchmakingClient.StartSearch(SessionToken, _fourPlayersChoice);

        Assert.Throws<ServerErrorException>(startSearch);
    }

    [Fact]
    public void StartSearch_LostConnection_ThrowsConnectionLostException()
    {
        _service.WhenForAnyArgs(service => service.StartSearch(default, default)).Throw(new CommunicationException());

        Action startSearch = () => _matchmakingClient.StartSearch(SessionToken, _fourPlayersChoice);

        Assert.Throws<ConnectionLostException>(startSearch);
    }

    [Fact]
    public void StartSearch_TimedOut_ThrowsConnectionLostException()
    {
        _service.WhenForAnyArgs(service => service.StartSearch(default, default)).Throw(new TimeoutException());

        Action startSearch = () => _matchmakingClient.StartSearch(SessionToken, _fourPlayersChoice);

        Assert.Throws<ConnectionLostException>(startSearch);
    }

    [Fact]
    public void CancelSearch_NullSessionToken_ThrowsArgumentNullException()
    {
        Action cancelSearch = () => _matchmakingClient.CancelSearch(null!);

        Assert.Throws<ArgumentNullException>("sessionToken", cancelSearch);
    }

    [Fact]
    public void CancelSearch_AnyToken_SendsTheToken()
    {
        _matchmakingClient.CancelSearch(SessionToken);

        _service.Received(1).CancelSearch(SessionToken);
    }

    [Fact]
    public void CancelSearch_LostConnection_ThrowsConnectionLostException()
    {
        _service.WhenForAnyArgs(service => service.CancelSearch(default)).Throw(new CommunicationException());

        Action cancelSearch = () => _matchmakingClient.CancelSearch(SessionToken);

        Assert.Throws<ConnectionLostException>(cancelSearch);
    }

    [Fact]
    public void ConfirmPresence_NullSessionToken_ThrowsArgumentNullException()
    {
        Action confirmPresence = () => _matchmakingClient.ConfirmPresence(null!);

        Assert.Throws<ArgumentNullException>("sessionToken", confirmPresence);
    }

    [Fact]
    public void ConfirmPresence_AnyToken_SendsTheToken()
    {
        _matchmakingClient.ConfirmPresence(SessionToken);

        _service.Received(1).ConfirmPresence(SessionToken);
    }

    [Fact]
    public void ConfirmPresence_TimedOut_ThrowsConnectionLostException()
    {
        _service.WhenForAnyArgs(service => service.ConfirmPresence(default)).Throw(new TimeoutException());

        Action confirmPresence = () => _matchmakingClient.ConfirmPresence(SessionToken);

        Assert.Throws<ConnectionLostException>(confirmPresence);
    }

    [Fact]
    public void MatchFound_Subscribed_ReceivesTheNotification()
    {
        MatchFoundEventArgs foundMatch = CreateFoundMatch();
        _matchmakingClient.MatchFound += RecordEvent;

        _notificationClient.RaiseMatchFound(foundMatch);

        Assert.Same(foundMatch, _receivedEventArgs);
    }

    [Fact]
    public void MatchFound_Unsubscribed_IgnoresTheNotification()
    {
        _matchmakingClient.MatchFound += RecordEvent;
        _matchmakingClient.MatchFound -= RecordEvent;

        _notificationClient.RaiseMatchFound(CreateFoundMatch());

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void PresenceRequested_Subscribed_ReceivesTheNotification()
    {
        var request = new PresenceRequestedEventArgs(TimeSpan.FromSeconds(ResponseSeconds));
        _matchmakingClient.PresenceRequested += RecordEvent;

        _notificationClient.RaisePresenceRequested(request);

        Assert.Same(request, _receivedEventArgs);
    }

    [Fact]
    public void PresenceRequested_Unsubscribed_IgnoresTheNotification()
    {
        _matchmakingClient.PresenceRequested += RecordEvent;
        _matchmakingClient.PresenceRequested -= RecordEvent;

        _notificationClient.RaisePresenceRequested(new PresenceRequestedEventArgs(TimeSpan.FromSeconds(ResponseSeconds)));

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void SearchEnded_Subscribed_ReceivesTheNotification()
    {
        var ending = new SearchEndedEventArgs(SearchEndReason.PresenceExpired);
        _matchmakingClient.SearchEnded += RecordEvent;

        _notificationClient.RaiseSearchEnded(ending);

        Assert.Same(ending, _receivedEventArgs);
    }

    [Fact]
    public void SearchEnded_Unsubscribed_IgnoresTheNotification()
    {
        _matchmakingClient.SearchEnded += RecordEvent;
        _matchmakingClient.SearchEnded -= RecordEvent;

        _notificationClient.RaiseSearchEnded(new SearchEndedEventArgs(SearchEndReason.PresenceExpired));

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void MatchTakenOver_Subscribed_ReceivesTheNotification()
    {
        _matchmakingClient.MatchTakenOver += RecordEvent;

        _notificationClient.RaiseMatchTakenOver();

        Assert.Same(EventArgs.Empty, _receivedEventArgs);
    }

    [Fact]
    public void MatchTakenOver_Unsubscribed_IgnoresTheNotification()
    {
        _matchmakingClient.MatchTakenOver += RecordEvent;
        _matchmakingClient.MatchTakenOver -= RecordEvent;

        _notificationClient.RaiseMatchTakenOver();

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void Disconnected_Subscribed_ReceivesTheNotification()
    {
        _matchmakingClient.Disconnected += RecordEvent;

        _notificationClient.RaiseDisconnected();

        Assert.Same(EventArgs.Empty, _receivedEventArgs);
    }

    [Fact]
    public void Disconnected_Unsubscribed_IgnoresTheNotification()
    {
        _matchmakingClient.Disconnected += RecordEvent;
        _matchmakingClient.Disconnected -= RecordEvent;

        _notificationClient.RaiseDisconnected();

        Assert.Null(_receivedEventArgs);
    }

    private static MatchFoundEventArgs CreateFoundMatch()
    {
        var format = new FoundMatchFormat(default, default, TenMinutes);
        return new MatchFoundEventArgs(MatchId, format, []);
    }

    private void RecordEvent(object? sender, EventArgs e)
    {
        _receivedEventArgs = e;
    }
}
