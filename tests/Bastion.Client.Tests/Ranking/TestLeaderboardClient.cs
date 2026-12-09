using System;
using System.ServiceModel;
using Bastion.Client.Networking.Ranking;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Leaderboards;
using Xunit;

namespace Bastion.Client.Tests.Ranking;

public sealed class TestLeaderboardClient
{
    private const string SessionToken = "session-token";
    private const int FirstPageIndex = 0;
    private const LeaderboardRejectionReason UnknownReason = (LeaderboardRejectionReason)99;

    private static readonly RankingSelection _globalClassicSelection =
        new(RankingGameMode.Classic, RankingScope.Global, FirstPageIndex);

    private readonly FakeLeaderboardService _service = new();
    private readonly LeaderboardClient _leaderboardClient;

    public TestLeaderboardClient()
    {
        var channel = new FakeServiceChannel<ILeaderboardService>(_service);
        _leaderboardClient = new LeaderboardClient(channel);
    }

    public static TheoryData<LeaderboardRejectionReason> RejectionReasons =>
        EnumTheoryData.ListAllValues<LeaderboardRejectionReason>();

    [Theory]
    [MemberData(nameof(RejectionReasons))]
    public void ListLeaderboardPage_RejectedFault_ThrowsSameRejection(LeaderboardRejectionReason reason)
    {
        var fault = new LeaderboardRejectedFault { Reason = reason };
        _service.Failure = new FaultException<LeaderboardRejectedFault>(fault);
        Action listLeaderboardPage = () => _leaderboardClient.ListLeaderboardPage(SessionToken, _globalClassicSelection);

        Exception? exception = Record.Exception(listLeaderboardPage);

        var rejected = exception as RankingRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void ListLeaderboardPage_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new LeaderboardRejectedFault { Reason = UnknownReason };
        _service.Failure = new FaultException<LeaderboardRejectedFault>(fault);

        Action listLeaderboardPage = () => _leaderboardClient.ListLeaderboardPage(SessionToken, _globalClassicSelection);

        Assert.Throws<ArgumentOutOfRangeException>(listLeaderboardPage);
    }
}
