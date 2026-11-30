using System;
using System.ServiceModel;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Matchmaking;
using Xunit;

namespace Bastion.Client.Tests.Matchmaking;

public sealed class TestMatchmakingClient
{
    private const string SessionToken = "session-token";
    private const byte TenMinutes = 10;

    private static readonly RankedSearchChoice _fourPlayersChoice =
        new RankedSearchChoice(RankedGameMode.FourPlayers, TenMinutes);

    private readonly FakeMatchmakingService _service = new FakeMatchmakingService();
    private readonly MatchmakingClient _matchmakingClient;

    public TestMatchmakingClient()
    {
        var channel = new FakeServiceChannel<IMatchmakingService>(_service);
        var notificationClient = new FakeNotificationClient();
        _matchmakingClient = new MatchmakingClient(channel, notificationClient);
    }

    [Fact]
    public void StartSearch_GuestAccountFault_ThrowsGuestAccount()
    {
        var fault = new SearchRejectedFault { Reason = SearchRejectionReason.GuestAccount };
        _service.Failure = new FaultException<SearchRejectedFault>(fault);
        Action startSearch = () => _matchmakingClient.StartSearch(SessionToken, _fourPlayersChoice);

        Exception? exception = Record.Exception(startSearch);

        var rejected = exception as SearchRejectedException;
        Assert.Equal(SearchRejection.GuestAccount, rejected?.Rejection);
    }

    [Fact]
    public void StartSearch_InvalidOptionsFault_ThrowsInvalidChoice()
    {
        var fault = new SearchRejectedFault { Reason = SearchRejectionReason.InvalidOptions };
        _service.Failure = new FaultException<SearchRejectedFault>(fault);
        Action startSearch = () => _matchmakingClient.StartSearch(SessionToken, _fourPlayersChoice);

        Exception? exception = Record.Exception(startSearch);

        var rejected = exception as SearchRejectedException;
        Assert.Equal(SearchRejection.InvalidChoice, rejected?.Rejection);
    }

    [Fact]
    public void StartSearch_FourPlayersChoice_SendsModeAndClock()
    {
        _matchmakingClient.StartSearch(SessionToken, _fourPlayersChoice);

        (SearchGameMode? GameMode, byte? ClockMinutes) sent =
            (_service.StartedOptions?.GameMode, _service.StartedOptions?.ClockMinutes);
        Assert.Equal((SearchGameMode.FourPlayers, TenMinutes), sent);
    }
}
