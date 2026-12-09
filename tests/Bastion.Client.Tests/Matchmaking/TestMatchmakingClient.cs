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
    private const SearchRejectionReason UnknownReason = (SearchRejectionReason)99;

    private static readonly RankedSearchChoice _fourPlayersChoice =
        new(RankedGameMode.FourPlayers, TenMinutes);

    private readonly FakeMatchmakingService _service = new();
    private readonly MatchmakingClient _matchmakingClient;

    public TestMatchmakingClient()
    {
        var channel = new FakeServiceChannel<IMatchmakingService>(_service);
        var notificationClient = new FakeNotificationClient();
        _matchmakingClient = new MatchmakingClient(channel, notificationClient);
    }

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
        _service.Failure = new FaultException<SearchRejectedFault>(fault);
        Action startSearch = () => _matchmakingClient.StartSearch(SessionToken, _fourPlayersChoice);

        Exception? exception = Record.Exception(startSearch);

        var rejected = exception as SearchRejectedException;
        Assert.Equal(expected, rejected?.Rejection);
    }

    [Fact]
    public void StartSearch_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new SearchRejectedFault { Reason = UnknownReason };
        _service.Failure = new FaultException<SearchRejectedFault>(fault);

        Action startSearch = () => _matchmakingClient.StartSearch(SessionToken, _fourPlayersChoice);

        Assert.Throws<ArgumentOutOfRangeException>(startSearch);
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
