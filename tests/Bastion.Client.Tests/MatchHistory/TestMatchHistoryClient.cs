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
    private const MatchHistoryRejectionReason UnknownReason = (MatchHistoryRejectionReason)99;

    private static readonly MatchHistoryQuery _firstPageQuery = new(
        HistoryModeFilter.Any,
        HistoryEndFilter.Any,
        FirstPageIndex);

    private readonly FakeMatchHistoryService _service = new();
    private readonly MatchHistoryClient _matchHistoryClient;

    public TestMatchHistoryClient()
    {
        var channel = new FakeServiceChannel<IMatchHistoryService>(_service);
        _matchHistoryClient = new MatchHistoryClient(channel);
    }

    public static TheoryData<MatchHistoryRejectionReason> RejectionReasons =>
        EnumTheoryData.ListAllValues<MatchHistoryRejectionReason>();

    [Theory]
    [MemberData(nameof(RejectionReasons))]
    public void ListMatchHistory_RejectedFault_ThrowsSameRejection(MatchHistoryRejectionReason reason)
    {
        var fault = new MatchHistoryRejectedFault { Reason = reason };
        _service.Failure = new FaultException<MatchHistoryRejectedFault>(fault);
        Action listMatchHistory = () => _matchHistoryClient.ListMatchHistory(SessionToken, _firstPageQuery);

        Exception? exception = Record.Exception(listMatchHistory);

        var rejected = exception as MatchHistoryRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void ListMatchHistory_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new MatchHistoryRejectedFault { Reason = UnknownReason };
        _service.Failure = new FaultException<MatchHistoryRejectedFault>(fault);

        Action listMatchHistory = () => _matchHistoryClient.ListMatchHistory(SessionToken, _firstPageQuery);

        Assert.Throws<ArgumentOutOfRangeException>(listMatchHistory);
    }

    [Fact]
    public void ListMatchHistory_UntypedFault_ThrowsServerErrorException()
    {
        _service.Failure = new FaultException();

        Action listMatchHistory = () => _matchHistoryClient.ListMatchHistory(SessionToken, _firstPageQuery);

        Assert.Throws<ServerErrorException>(listMatchHistory);
    }
}
