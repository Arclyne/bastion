using System;
using System.Collections.Generic;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Ranking;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Leaderboards;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bastion.Client.Tests.Ranking;

public sealed class TestLeaderboardClient
{
    private const string SessionToken = "session-token";
    private const int FirstPageIndex = 0;
    private const int SecondPageIndex = 1;
    private const int SinglePageCount = 1;
    private const int TwoPages = 2;
    private const int OwnPosition = 37;
    private const int FirstPosition = 1;
    private const string SearchText = "marta";
    private const LeaderboardRejectionReason UnknownReason = (LeaderboardRejectionReason)99;

    private static readonly RankingSelection _globalClassicSelection =
        new(RankingGameMode.Classic, RankingScope.Global, FirstPageIndex);
    private static readonly RankingSelection _friendsFourPlayerSelection =
        new(RankingGameMode.FourPlayers, RankingScope.Friends, SecondPageIndex);
    private static readonly RankingSearchTerm _quickSearchTerm = new(RankingGameMode.Quick, SearchText);

    private readonly ILeaderboardService _service = Substitute.For<ILeaderboardService>();
    private readonly LeaderboardClient _leaderboardClient;

    public TestLeaderboardClient()
    {
        var emptyPage = new LeaderboardPage
        {
            Entries = [],
            PageCount = SinglePageCount,
            OwnEntry = new LeaderboardEntry(),
        };
        _service.ListLeaderboardPage(default, default).ReturnsForAnyArgs(emptyPage);
        _service.SearchLeaderboardPlayers(default, default).ReturnsForAnyArgs([]);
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
        _service.ListLeaderboardPage(default, default)
            .ThrowsForAnyArgs(new FaultException<LeaderboardRejectedFault>(fault));
        Action listLeaderboardPage = () => _leaderboardClient.ListLeaderboardPage(SessionToken, _globalClassicSelection);

        Exception? exception = Record.Exception(listLeaderboardPage);

        var rejected = exception as RankingRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void ListLeaderboardPage_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new LeaderboardRejectedFault { Reason = UnknownReason };
        _service.ListLeaderboardPage(default, default)
            .ThrowsForAnyArgs(new FaultException<LeaderboardRejectedFault>(fault));

        Action listLeaderboardPage = () => _leaderboardClient.ListLeaderboardPage(SessionToken, _globalClassicSelection);

        Assert.Throws<ArgumentOutOfRangeException>(listLeaderboardPage);
    }

    [Fact]
    public void ListLeaderboardPage_NullSessionToken_ThrowsArgumentNullException()
    {
        Action listLeaderboardPage = () => _leaderboardClient.ListLeaderboardPage(null!, _globalClassicSelection);

        Assert.Throws<ArgumentNullException>("sessionToken", listLeaderboardPage);
    }

    [Fact]
    public void ListLeaderboardPage_NullSelection_ThrowsArgumentNullException()
    {
        Action listLeaderboardPage = () => _leaderboardClient.ListLeaderboardPage(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("selection", listLeaderboardPage);
    }

    [Fact]
    public void ListLeaderboardPage_AnySelection_SendsTokenAndSelection()
    {
        _leaderboardClient.ListLeaderboardPage(SessionToken, _friendsFourPlayerSelection);

        _service.Received(1).ListLeaderboardPage(
            SessionToken,
            Arg.Is<LeaderboardSelection>(selection =>
                selection.GameMode == LeaderboardGameMode.FourPlayers
                && selection.Scope == LeaderboardScope.Friends
                && selection.PageIndex == SecondPageIndex));
    }

    [Fact]
    public void ListLeaderboardPage_ServerPage_KeepsThePaging()
    {
        _service.ListLeaderboardPage(default, default).ReturnsForAnyArgs(CreatePage(SecondPageIndex, TwoPages));

        RankingPage page = _leaderboardClient.ListLeaderboardPage(SessionToken, _friendsFourPlayerSelection);

        Assert.Equal(new RankingPaging(SecondPageIndex, TwoPages), page.Paging);
    }

    [Fact]
    public void ListLeaderboardPage_ServerPage_KeepsOwnPosition()
    {
        _service.ListLeaderboardPage(default, default).ReturnsForAnyArgs(CreatePage(SecondPageIndex, TwoPages));

        RankingPage page = _leaderboardClient.ListLeaderboardPage(SessionToken, _friendsFourPlayerSelection);

        Assert.Equal(OwnPosition, page.OwnEntry.Position);
    }

    [Fact]
    public void ListLeaderboardPage_LostConnection_ThrowsConnectionLostException()
    {
        _service.ListLeaderboardPage(default, default).ThrowsForAnyArgs(new CommunicationException());

        Action listLeaderboardPage = () => _leaderboardClient.ListLeaderboardPage(SessionToken, _globalClassicSelection);

        Assert.Throws<ConnectionLostException>(listLeaderboardPage);
    }

    [Fact]
    public void ListLeaderboardPage_TimedOut_ThrowsConnectionLostException()
    {
        _service.ListLeaderboardPage(default, default).ThrowsForAnyArgs(new TimeoutException());

        Action listLeaderboardPage = () => _leaderboardClient.ListLeaderboardPage(SessionToken, _globalClassicSelection);

        Assert.Throws<ConnectionLostException>(listLeaderboardPage);
    }

    [Fact]
    public void SearchLeaderboardPlayers_NullSessionToken_ThrowsArgumentNullException()
    {
        Action searchPlayers = () => _leaderboardClient.SearchLeaderboardPlayers(null!, _quickSearchTerm);

        Assert.Throws<ArgumentNullException>("sessionToken", searchPlayers);
    }

    [Fact]
    public void SearchLeaderboardPlayers_NullSearchTerm_ThrowsArgumentNullException()
    {
        Action searchPlayers = () => _leaderboardClient.SearchLeaderboardPlayers(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("searchTerm", searchPlayers);
    }

    [Fact]
    public void SearchLeaderboardPlayers_AnyTerm_SendsTokenAndTerm()
    {
        _leaderboardClient.SearchLeaderboardPlayers(SessionToken, _quickSearchTerm);

        _service.Received(1).SearchLeaderboardPlayers(
            SessionToken,
            Arg.Is<LeaderboardSearchTerm>(searchTerm =>
                searchTerm.GameMode == LeaderboardGameMode.Quick && searchTerm.Text == SearchText));
    }

    [Fact]
    public void SearchLeaderboardPlayers_ServerEntries_KeepsThePosition()
    {
        LeaderboardEntry[] serverEntries = [new LeaderboardEntry { Position = FirstPosition }];
        _service.SearchLeaderboardPlayers(default, default).ReturnsForAnyArgs(serverEntries);

        IReadOnlyList<RankingEntry> entries = _leaderboardClient.SearchLeaderboardPlayers(SessionToken, _quickSearchTerm);

        Assert.Equal(FirstPosition, entries[0].Position);
    }

    private static LeaderboardPage CreatePage(int pageIndex, int pageCount)
    {
        var ownEntry = new LeaderboardEntry { Position = OwnPosition };
        var page = new LeaderboardPage
        {
            Entries = [ownEntry],
            PageIndex = pageIndex,
            PageCount = pageCount,
            OwnEntry = ownEntry,
        };
        return page;
    }
}
