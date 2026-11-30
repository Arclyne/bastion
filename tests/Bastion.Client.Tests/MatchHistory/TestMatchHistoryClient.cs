using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.MatchHistory;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.MatchHistory;
using Xunit;

namespace Bastion.Client.Tests.MatchHistory;

public sealed class TestMatchHistoryClient
{
    private const string SessionToken = "session-token";
    private const int FirstPageIndex = 0;

    private static readonly MatchHistoryQuery _firstPageQuery = new MatchHistoryQuery(
        HistoryModeFilter.Any,
        HistoryEndFilter.Any,
        FirstPageIndex);

    private readonly FakeMatchHistoryService _service = new FakeMatchHistoryService();
    private readonly MatchHistoryClient _matchHistoryClient;

    public TestMatchHistoryClient()
    {
        var channel = new FakeServiceChannel<IMatchHistoryService>(_service);
        _matchHistoryClient = new MatchHistoryClient(channel);
    }

    [Theory]
    [InlineData(MatchHistoryRejectionReason.InvalidSelection, MatchHistoryRejection.InvalidSelection)]
    [InlineData(MatchHistoryRejectionReason.GuestAccount, MatchHistoryRejection.GuestAccount)]
    public void ListMatchHistory_RejectedFault_ThrowsRejection(
        MatchHistoryRejectionReason reason,
        MatchHistoryRejection expected)
    {
        var fault = new MatchHistoryRejectedFault { Reason = reason };
        _service.Failure = new FaultException<MatchHistoryRejectedFault>(fault);
        Action listMatchHistory = () => _matchHistoryClient.ListMatchHistory(SessionToken, _firstPageQuery);

        Exception? exception = Record.Exception(listMatchHistory);

        var rejected = exception as MatchHistoryRejectedException;
        Assert.Equal(expected, rejected?.Rejection);
    }

    [Fact]
    public void ListMatchHistory_UntypedFault_ThrowsServerErrorException()
    {
        _service.Failure = new FaultException();

        Action listMatchHistory = () => _matchHistoryClient.ListMatchHistory(SessionToken, _firstPageQuery);

        Assert.Throws<ServerErrorException>(listMatchHistory);
    }
}
