using System;
using System.Collections.Generic;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.MatchHistory;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Networking.Ranking;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Leaderboards;
using Bastion.Contracts.MatchHistory;
using Bastion.Contracts.Matches;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;
using SelectionSummary = (string GameMode, string EndReason, int PageIndex);

namespace Bastion.Client.Tests.MatchHistory;

public sealed class TestMatchHistoryClient
{
    private const string SessionToken = "session-token";
    private const int FirstPageIndex = 0;
    private const int ThirdPageIndex = 2;
    private const int PageCount = 5;
    private const short EloChange = -12;
    private const string RivalNickname = "torre_norte";
    private const string RivalFriendCode = "4821";
    private const HistoryModeFilter UnknownModeFilter = (HistoryModeFilter)99;
    private const HistoryEndFilter UnknownEndFilter = (HistoryEndFilter)99;
    private const ParticipationResult UnknownResult = (ParticipationResult)99;
    private const MatchHistoryRejectionReason UnknownReason = (MatchHistoryRejectionReason)99;

    private static readonly MatchHistoryQuery _firstPageQuery = new(
        HistoryModeFilter.Any,
        HistoryEndFilter.Any,
        FirstPageIndex);

    private static readonly DateTime _startedAt = new(2026, 12, 9, 17, 30, 0, DateTimeKind.Utc);
    private static readonly DateTime _endedAt = new(2026, 12, 9, 17, 52, 0, DateTimeKind.Utc);

    private readonly IMatchHistoryService _service = Substitute.For<IMatchHistoryService>();
    private readonly MatchHistoryClient _matchHistoryClient;

    public TestMatchHistoryClient()
    {
        AnswerWithPage(new MatchHistoryPage { Entries = [] });
        var channel = new FakeServiceChannel<IMatchHistoryService>(_service);
        _matchHistoryClient = new MatchHistoryClient(channel);
    }

    public static TheoryData<MatchHistoryRejectionReason> RejectionReasons =>
        EnumTheoryData.ListAllValues<MatchHistoryRejectionReason>();

    public static TheoryData<HistoryModeFilter> ModeFilters => EnumTheoryData.ListAllValues<HistoryModeFilter>();

    public static TheoryData<HistoryEndFilter> EndFilters => EnumTheoryData.ListAllValues<HistoryEndFilter>();

    public static TheoryData<ParticipationResult> Results => EnumTheoryData.ListAllValues<ParticipationResult>();

    [Theory]
    [MemberData(nameof(RejectionReasons))]
    public void ListMatchHistory_RejectedFault_ThrowsSameRejection(MatchHistoryRejectionReason reason)
    {
        var fault = new MatchHistoryRejectedFault { Reason = reason };
        _service.ListMatchHistory(default, default)
            .ThrowsForAnyArgs(new FaultException<MatchHistoryRejectedFault>(fault));
        Action listMatchHistory = () => _matchHistoryClient.ListMatchHistory(SessionToken, _firstPageQuery);

        Exception? exception = Record.Exception(listMatchHistory);

        var rejected = exception as MatchHistoryRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void ListMatchHistory_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new MatchHistoryRejectedFault { Reason = UnknownReason };
        _service.ListMatchHistory(default, default)
            .ThrowsForAnyArgs(new FaultException<MatchHistoryRejectedFault>(fault));

        Action listMatchHistory = () => _matchHistoryClient.ListMatchHistory(SessionToken, _firstPageQuery);

        Assert.Throws<ArgumentOutOfRangeException>(listMatchHistory);
    }

    [Fact]
    public void ListMatchHistory_UntypedFault_ThrowsServerErrorException()
    {
        _service.ListMatchHistory(default, default).ThrowsForAnyArgs(new FaultException());

        Action listMatchHistory = () => _matchHistoryClient.ListMatchHistory(SessionToken, _firstPageQuery);

        Assert.Throws<ServerErrorException>(listMatchHistory);
    }

    [Fact]
    public void ListMatchHistory_NullSessionToken_ThrowsArgumentNullException()
    {
        Action listMatchHistory = () => _matchHistoryClient.ListMatchHistory(null!, _firstPageQuery);

        Assert.Throws<ArgumentNullException>("sessionToken", listMatchHistory);
    }

    [Fact]
    public void ListMatchHistory_NullQuery_ThrowsArgumentNullException()
    {
        Action listMatchHistory = () => _matchHistoryClient.ListMatchHistory(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("query", listMatchHistory);
    }

    [Fact]
    public void ListMatchHistory_AnyQuery_SendsTheSessionToken()
    {
        _matchHistoryClient.ListMatchHistory(SessionToken, _firstPageQuery);

        _service.Received(1).ListMatchHistory(SessionToken, Arg.Any<MatchHistorySelection>());
    }

    [Theory]
    [MemberData(nameof(ModeFilters))]
    public void ListMatchHistory_AnyModeFilter_SendsSameModeFilter(HistoryModeFilter modeFilter)
    {
        var query = new MatchHistoryQuery(modeFilter, HistoryEndFilter.Any, FirstPageIndex);

        _matchHistoryClient.ListMatchHistory(SessionToken, query);

        _service.Received(1).ListMatchHistory(
            Arg.Any<string>(),
            Arg.Is<MatchHistorySelection>(selection => selection.GameMode.ToString() == modeFilter.ToString()));
    }

    [Theory]
    [MemberData(nameof(EndFilters))]
    public void ListMatchHistory_AnyEndFilter_SendsSameEndFilter(HistoryEndFilter endFilter)
    {
        var query = new MatchHistoryQuery(HistoryModeFilter.Any, endFilter, FirstPageIndex);

        _matchHistoryClient.ListMatchHistory(SessionToken, query);

        _service.Received(1).ListMatchHistory(
            Arg.Any<string>(),
            Arg.Is<MatchHistorySelection>(selection => selection.EndReason.ToString() == endFilter.ToString()));
    }

    [Fact]
    public void ListMatchHistory_FilteredQuery_SendsFiltersAndPage()
    {
        var query = new MatchHistoryQuery(HistoryModeFilter.Quick, HistoryEndFilter.Draw, ThirdPageIndex);
        SelectionSummary expectedSelection = (
            nameof(MatchHistoryModeFilter.Quick),
            nameof(MatchHistoryEndFilter.Draw),
            ThirdPageIndex);

        _matchHistoryClient.ListMatchHistory(SessionToken, query);

        _service.Received(1).ListMatchHistory(
            Arg.Any<string>(),
            Arg.Is<MatchHistorySelection>(selection => Summarize(selection).Equals(expectedSelection)));
    }

    [Fact]
    public void ListMatchHistory_UnknownModeFilter_ThrowsArgumentOutOfRangeException()
    {
        var query = new MatchHistoryQuery(UnknownModeFilter, HistoryEndFilter.Any, FirstPageIndex);

        Action listMatchHistory = () => _matchHistoryClient.ListMatchHistory(SessionToken, query);

        Assert.Throws<ArgumentOutOfRangeException>(listMatchHistory);
    }

    [Fact]
    public void ListMatchHistory_UnknownEndFilter_ThrowsArgumentOutOfRangeException()
    {
        var query = new MatchHistoryQuery(HistoryModeFilter.Any, UnknownEndFilter, FirstPageIndex);

        Action listMatchHistory = () => _matchHistoryClient.ListMatchHistory(SessionToken, query);

        Assert.Throws<ArgumentOutOfRangeException>(listMatchHistory);
    }

    [Fact]
    public void ListMatchHistory_AnyPage_KeepsThePaging()
    {
        AnswerWithPage(new MatchHistoryPage
        {
            Entries = [],
            PageIndex = ThirdPageIndex,
            PageCount = PageCount,
        });

        HistoryPage page = _matchHistoryClient.ListMatchHistory(SessionToken, _firstPageQuery);

        Assert.Equal((ThirdPageIndex, PageCount), (page.PageIndex, page.PageCount));
    }

    [Fact]
    public void ListMatchHistory_PageWithoutEntries_ThrowsServerErrorException()
    {
        AnswerWithPage(new MatchHistoryPage());

        Action listMatchHistory = () => _matchHistoryClient.ListMatchHistory(SessionToken, _firstPageQuery);

        Assert.Throws<ServerErrorException>(listMatchHistory);
    }

    [Fact]
    public void ListMatchHistory_PageWithNullEntry_ThrowsServerErrorException()
    {
        AnswerWithPage(new MatchHistoryPage { Entries = [null!] });

        Action listMatchHistory = () => _matchHistoryClient.ListMatchHistory(SessionToken, _firstPageQuery);

        Assert.Throws<ServerErrorException>(listMatchHistory);
    }

    [Fact]
    public void ListMatchHistory_FourPlayerEntry_KeepsTheMode()
    {
        AnswerWithEntry(CreateEntry());

        HistoryMatch match = ListSingleMatch();

        Assert.Equal(RankingGameMode.FourPlayers, match.Lineup.GameMode);
    }

    [Fact]
    public void ListMatchHistory_EntryWithRival_KeepsTheRival()
    {
        AnswerWithEntry(CreateEntry());
        IReadOnlyList<PlayerTag> expectedRivals = [new PlayerTag(RivalNickname, RivalFriendCode)];

        HistoryMatch match = ListSingleMatch();

        Assert.Equal(expectedRivals, match.Lineup.Rivals);
    }

    [Fact]
    public void ListMatchHistory_EntryWithoutRivals_HasNoRivals()
    {
        MatchHistoryEntry entry = CreateEntry();
        entry.Rivals = null;
        AnswerWithEntry(entry);

        HistoryMatch match = ListSingleMatch();

        Assert.Empty(match.Lineup.Rivals);
    }

    [Fact]
    public void ListMatchHistory_LostOnTime_KeepsTheOutcome()
    {
        AnswerWithEntry(CreateEntry());
        var expectedOutcome = new HistoryOutcome
        {
            Result = HistoryResult.Lost,
            EndReason = EndedMatchReason.Timeout,
            HasEloChange = true,
            EloChange = EloChange,
        };

        HistoryMatch match = ListSingleMatch();

        Assert.Equal(expectedOutcome, match.Outcome);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ListMatchHistory_AnyEloFlag_KeepsWhetherTheEloChanged(bool hasEloChange)
    {
        MatchHistoryEntry entry = CreateEntry();
        entry.HasEloChange = hasEloChange;
        AnswerWithEntry(entry);

        HistoryMatch match = ListSingleMatch();

        Assert.Equal(hasEloChange, match.Outcome.HasEloChange);
    }

    [Theory]
    [MemberData(nameof(Results))]
    public void ListMatchHistory_AnyResult_KeepsSameResult(ParticipationResult result)
    {
        MatchHistoryEntry entry = CreateEntry();
        entry.Result = result;
        AnswerWithEntry(entry);

        HistoryMatch match = ListSingleMatch();

        Assert.Equal(result.ToString(), match.Outcome.Result.ToString());
    }

    [Fact]
    public void ListMatchHistory_UnknownResult_ThrowsArgumentOutOfRangeException()
    {
        MatchHistoryEntry entry = CreateEntry();
        entry.Result = UnknownResult;
        AnswerWithEntry(entry);

        Action listMatchHistory = () => _matchHistoryClient.ListMatchHistory(SessionToken, _firstPageQuery);

        Assert.Throws<ArgumentOutOfRangeException>(listMatchHistory);
    }

    [Fact]
    public void ListMatchHistory_AnyEntry_KeepsThePeriod()
    {
        AnswerWithEntry(CreateEntry());

        HistoryMatch match = ListSingleMatch();

        Assert.Equal(new MatchPeriod(_startedAt, _endedAt), match.Period);
    }

    [Fact]
    public void ListMatchHistory_LostConnection_ThrowsConnectionLostException()
    {
        _service.ListMatchHistory(default, default).ThrowsForAnyArgs(new CommunicationException());

        Action listMatchHistory = () => _matchHistoryClient.ListMatchHistory(SessionToken, _firstPageQuery);

        Assert.Throws<ConnectionLostException>(listMatchHistory);
    }

    [Fact]
    public void ListMatchHistory_TimedOut_ThrowsConnectionLostException()
    {
        _service.ListMatchHistory(default, default).ThrowsForAnyArgs(new TimeoutException());

        Action listMatchHistory = () => _matchHistoryClient.ListMatchHistory(SessionToken, _firstPageQuery);

        Assert.Throws<ConnectionLostException>(listMatchHistory);
    }

    private static MatchHistoryEntry CreateEntry()
    {
        var rival = new MatchHistoryRival
        {
            Nickname = RivalNickname,
            FriendCode = RivalFriendCode,
        };
        var entry = new MatchHistoryEntry
        {
            GameMode = LeaderboardGameMode.FourPlayers,
            IsRanked = true,
            Result = ParticipationResult.Lost,
            EndReason = MatchEndReason.Timeout,
            EloChange = EloChange,
            HasEloChange = true,
            StartedAt = _startedAt,
            EndedAt = _endedAt,
            Rivals = [rival],
        };
        return entry;
    }

    private static SelectionSummary Summarize(MatchHistorySelection selection)
    {
        string gameMode = selection.GameMode.ToString();
        string endReason = selection.EndReason.ToString();
        return (gameMode, endReason, selection.PageIndex);
    }

    private void AnswerWithEntry(MatchHistoryEntry entry)
    {
        AnswerWithPage(new MatchHistoryPage { Entries = [entry] });
    }

    private void AnswerWithPage(MatchHistoryPage page)
    {
        _service.ListMatchHistory(default, default).ReturnsForAnyArgs(page);
    }

    private HistoryMatch ListSingleMatch()
    {
        HistoryPage page = _matchHistoryClient.ListMatchHistory(SessionToken, _firstPageQuery);
        return page.Matches[0];
    }
}
