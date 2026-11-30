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
        Action startSearch = () => _matchmakingClient.StartSearch(SessionToken);

        Exception? exception = Record.Exception(startSearch);

        var rejected = exception as SearchRejectedException;
        Assert.Equal(SearchRejection.GuestAccount, rejected?.Rejection);
    }
}
