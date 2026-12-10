using System;
using System.Linq;
using Bastion.Contracts.Leaderboards;
using Bastion.Contracts.Sessions;
using Bastion.Domain.GameModes;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Ranking;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Leaderboards;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;
using EntrySummary = (string? Nickname, string? FriendCode, byte IconId, string? PhotoId, int Position, short EloRating, int MatchesPlayed);

namespace Bastion.Server.Host.Tests.Leaderboards;

public sealed class TestLeaderboardService
{
    private const string SessionToken = "open-session-token";
    private const string SearchText = "mar";
    private const string FirstNickname = "marta_muros";
    private const string FirstFriendCode = "MRT4KQ";
    private const string SecondNickname = "mario_torres";
    private const string SecondFriendCode = "MRO2PL";
    private const string OwnNickname = "luis_quo";
    private const string OwnFriendCode = "LQU8VN";
    private const string FirstPhotoId = "photo-marta";
    private const int FirstAccountId = 9;
    private const int SecondAccountId = 12;
    private const int OwnAccountId = 7;
    private const byte FirstIconId = 3;
    private const byte SecondIconId = 5;
    private const int SecondPageIndex = 1;
    private const int PageCount = 4;
    private const int QualifiedPlayerCount = 37;
    private const int FirstPosition = 11;
    private const int SecondPosition = 12;
    private const short FirstElo = 1204;
    private const short SecondElo = 1198;
    private const short OwnElo = 1000;
    private const int FirstMatchesPlayed = 40;
    private const int SecondMatchesPlayed = 22;
    private const int OwnMatchesPlayed = 4;
    private const RankingRejection UnknownRejection = (RankingRejection)99;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly LeaderboardSelection _selection = new()
    {
        GameMode = LeaderboardGameMode.Classic,
        Scope = LeaderboardScope.Global,
        PageIndex = SecondPageIndex,
    };

    private static readonly LeaderboardSearchTerm _searchTerm = new()
    {
        GameMode = LeaderboardGameMode.Quick,
        Text = SearchText,
    };

    private static readonly RankingEntry _firstEntry = new(
        new PlayerIdentity(FirstAccountId, FirstNickname, FirstFriendCode)
        {
            IconId = FirstIconId,
            PhotoId = FirstPhotoId,
        },
        FirstPosition,
        new EloSummary(FirstElo, FirstMatchesPlayed));

    private static readonly RankingEntry _secondEntry = new(
        new PlayerIdentity(SecondAccountId, SecondNickname, SecondFriendCode)
        {
            IconId = SecondIconId,
        },
        SecondPosition,
        new EloSummary(SecondElo, SecondMatchesPlayed));

    private static readonly RankingEntry _unrankedOwnEntry = new(
        new PlayerIdentity(OwnAccountId, OwnNickname, OwnFriendCode),
        RankingEntry.NoPosition,
        new EloSummary(OwnElo, OwnMatchesPlayed));

    private static readonly EntrySummary[] _expectedEntries =
    [
        (FirstNickname, FirstFriendCode, FirstIconId, FirstPhotoId, FirstPosition, FirstElo, FirstMatchesPlayed),
        (SecondNickname, SecondFriendCode, SecondIconId, string.Empty, SecondPosition, SecondElo, SecondMatchesPlayed),
    ];

    private readonly IRankingService _rankingService = Substitute.For<IRankingService>();
    private readonly LeaderboardService _leaderboardService;

    public TestLeaderboardService()
    {
        _rankingService.ListRankingPage(default!, default!, default).ReturnsForAnyArgs(CreatePage());
        _rankingService.SearchRanking(default!, default!, default).ReturnsForAnyArgs([]);
        var clock = new FixedTimeProvider(_now);
        _leaderboardService = new LeaderboardService(_rankingService, clock);
    }

    public static TheoryData<LeaderboardGameMode, GameModeCode> GameModes => new()
    {
        { LeaderboardGameMode.Classic, GameModeCode.Classic },
        { LeaderboardGameMode.FourPlayers, GameModeCode.FourPlayers },
        { LeaderboardGameMode.Quick, GameModeCode.Quick },
    };

    public static TheoryData<LeaderboardScope, RankingScope> Scopes => new()
    {
        { LeaderboardScope.Global, RankingScope.Global },
        { LeaderboardScope.Friends, RankingScope.Friends },
    };

    public static TheoryData<RankingRejection, LeaderboardRejectionReason> Rejections => new()
    {
        { RankingRejection.MissingQuery, LeaderboardRejectionReason.MissingQuery },
        { RankingRejection.GameModeUnavailable, LeaderboardRejectionReason.GameModeUnavailable },
    };

    [Theory]
    [MemberData(nameof(GameModes))]
    public void ListLeaderboardPage_GameMode_AsksForItsGameModeCode(LeaderboardGameMode gameMode, GameModeCode expectedCode)
    {
        var selection = new LeaderboardSelection { GameMode = gameMode, Scope = LeaderboardScope.Global };

        _leaderboardService.ListLeaderboardPage(SessionToken, selection);

        _rankingService.Received(1).ListRankingPage(
            Arg.Any<string>(),
            Arg.Is<RankingSelection>(rankingSelection => rankingSelection.GameModeCode == expectedCode),
            Arg.Any<DateTime>());
    }

    [Theory]
    [MemberData(nameof(Scopes))]
    public void ListLeaderboardPage_Scope_AsksForItsRankingScope(LeaderboardScope scope, RankingScope expectedScope)
    {
        var selection = new LeaderboardSelection { GameMode = LeaderboardGameMode.Classic, Scope = scope };

        _leaderboardService.ListLeaderboardPage(SessionToken, selection);

        _rankingService.Received(1).ListRankingPage(
            Arg.Any<string>(),
            Arg.Is<RankingSelection>(rankingSelection => rankingSelection.Scope == expectedScope),
            Arg.Any<DateTime>());
    }

    [Fact]
    public void ListLeaderboardPage_SecondPage_AsksWithSameTokenPageAndClockTime()
    {
        _leaderboardService.ListLeaderboardPage(SessionToken, _selection);

        _rankingService.Received(1).ListRankingPage(
            SessionToken,
            Arg.Is<RankingSelection>(rankingSelection => rankingSelection.PageIndex == SecondPageIndex),
            _now);
    }

    [Fact]
    public void ListLeaderboardPage_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action listPage = () => _leaderboardService.ListLeaderboardPage(null, _selection);

        Assert.Throws<FaultException<InvalidSessionFault>>(listPage);
    }

    [Fact]
    public void ListLeaderboardPage_NullSelection_ThrowsMissingQueryRejection()
    {
        Action listPage = () => _leaderboardService.ListLeaderboardPage(SessionToken, null);

        Assert.Equal(LeaderboardRejectionReason.MissingQuery, RecordRejectionReason(listPage));
    }

    [Fact]
    public void ListLeaderboardPage_InvalidSession_ThrowsInvalidSessionFault()
    {
        _rankingService.ListRankingPage(default!, default!, default).ThrowsForAnyArgs(new InvalidSessionException());

        Action listPage = () => _leaderboardService.ListLeaderboardPage(SessionToken, _selection);

        Assert.Throws<FaultException<InvalidSessionFault>>(listPage);
    }

    [Fact]
    public void ListLeaderboardPage_GuestAccount_ThrowsGuestAccountRejection()
    {
        _rankingService.ListRankingPage(default!, default!, default).ThrowsForAnyArgs(new GuestAccountException());

        Action listPage = () => _leaderboardService.ListLeaderboardPage(SessionToken, _selection);

        Assert.Equal(LeaderboardRejectionReason.GuestAccount, RecordRejectionReason(listPage));
    }

    [Theory]
    [MemberData(nameof(Rejections))]
    public void ListLeaderboardPage_Rejected_ThrowsSameReason(
        RankingRejection rejection,
        LeaderboardRejectionReason expectedReason)
    {
        _rankingService.ListRankingPage(default!, default!, default)
            .ThrowsForAnyArgs(new RankingRejectedException(rejection));

        Action listPage = () => _leaderboardService.ListLeaderboardPage(SessionToken, _selection);

        Assert.Equal(expectedReason, RecordRejectionReason(listPage));
    }

    [Fact]
    public void ListLeaderboardPage_UnknownRejection_ThrowsArgumentOutOfRangeException()
    {
        _rankingService.ListRankingPage(default!, default!, default)
            .ThrowsForAnyArgs(new RankingRejectedException(UnknownRejection));

        Action listPage = () => _leaderboardService.ListLeaderboardPage(SessionToken, _selection);

        Assert.Throws<ArgumentOutOfRangeException>(listPage);
    }

    [Fact]
    public void ListLeaderboardPage_DatabaseFailure_LeavesFailureToFaultHandler()
    {
        _rankingService.ListRankingPage(default!, default!, default).ThrowsForAnyArgs(new FakeDbException());

        Action listPage = () => _leaderboardService.ListLeaderboardPage(SessionToken, _selection);

        Assert.Throws<FakeDbException>(listPage);
    }

    [Fact]
    public void ListLeaderboardPage_RankingPage_ReturnsSamePaging()
    {
        _rankingService.ListRankingPage(default!, default!, default).ReturnsForAnyArgs(CreatePage());

        LeaderboardPage page = _leaderboardService.ListLeaderboardPage(SessionToken, _selection);

        Assert.Equal((SecondPageIndex, PageCount, QualifiedPlayerCount), (page.PageIndex, page.PageCount, page.QualifiedPlayerCount));
    }

    [Fact]
    public void ListLeaderboardPage_RankingPage_ReturnsSameEntriesInOrder()
    {
        _rankingService.ListRankingPage(default!, default!, default).ReturnsForAnyArgs(CreatePage());

        LeaderboardPage page = _leaderboardService.ListLeaderboardPage(SessionToken, _selection);

        Assert.Equal(_expectedEntries, SummarizeEntries(page.Entries ?? []));
    }

    [Fact]
    public void ListLeaderboardPage_UnrankedOwnEntry_ReturnsOwnEntryWithoutPosition()
    {
        _rankingService.ListRankingPage(default!, default!, default).ReturnsForAnyArgs(CreatePage());
        var expectedEntry = new EntrySummary(
            OwnNickname,
            OwnFriendCode,
            _unrankedOwnEntry.Player.IconId,
            string.Empty,
            LeaderboardEntry.NoPosition,
            OwnElo,
            OwnMatchesPlayed);

        LeaderboardPage page = _leaderboardService.ListLeaderboardPage(SessionToken, _selection);

        LeaderboardEntry ownEntry = page.OwnEntry ?? new LeaderboardEntry();
        Assert.Equal(expectedEntry, SummarizeEntry(ownEntry));
    }

    [Fact]
    public void SearchLeaderboardPlayers_SearchTerm_AsksWithSameTokenTermAndClockTime()
    {
        var expectedSearchTerm = new RankingSearchTerm(GameModeCode.Quick, SearchText);

        _leaderboardService.SearchLeaderboardPlayers(SessionToken, _searchTerm);

        _rankingService.Received(1).SearchRanking(SessionToken, expectedSearchTerm, _now);
    }

    [Fact]
    public void SearchLeaderboardPlayers_NullText_AsksWithEmptyText()
    {
        var searchTerm = new LeaderboardSearchTerm { GameMode = LeaderboardGameMode.Classic };

        _leaderboardService.SearchLeaderboardPlayers(SessionToken, searchTerm);

        _rankingService.Received(1).SearchRanking(
            SessionToken,
            Arg.Is<RankingSearchTerm>(rankingSearchTerm => rankingSearchTerm.Text == string.Empty),
            _now);
    }

    [Fact]
    public void SearchLeaderboardPlayers_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action search = () => _leaderboardService.SearchLeaderboardPlayers(null, _searchTerm);

        Assert.Throws<FaultException<InvalidSessionFault>>(search);
    }

    [Fact]
    public void SearchLeaderboardPlayers_NullSearchTerm_ThrowsMissingQueryRejection()
    {
        Action search = () => _leaderboardService.SearchLeaderboardPlayers(SessionToken, null);

        Assert.Equal(LeaderboardRejectionReason.MissingQuery, RecordRejectionReason(search));
    }

    [Fact]
    public void SearchLeaderboardPlayers_InvalidSession_ThrowsInvalidSessionFault()
    {
        _rankingService.SearchRanking(default!, default!, default).ThrowsForAnyArgs(new InvalidSessionException());

        Action search = () => _leaderboardService.SearchLeaderboardPlayers(SessionToken, _searchTerm);

        Assert.Throws<FaultException<InvalidSessionFault>>(search);
    }

    [Fact]
    public void SearchLeaderboardPlayers_GuestAccount_ThrowsGuestAccountRejection()
    {
        _rankingService.SearchRanking(default!, default!, default).ThrowsForAnyArgs(new GuestAccountException());

        Action search = () => _leaderboardService.SearchLeaderboardPlayers(SessionToken, _searchTerm);

        Assert.Equal(LeaderboardRejectionReason.GuestAccount, RecordRejectionReason(search));
    }

    [Fact]
    public void SearchLeaderboardPlayers_GameModeUnavailable_ThrowsGameModeUnavailableRejection()
    {
        _rankingService.SearchRanking(default!, default!, default)
            .ThrowsForAnyArgs(new RankingRejectedException(RankingRejection.GameModeUnavailable));

        Action search = () => _leaderboardService.SearchLeaderboardPlayers(SessionToken, _searchTerm);

        Assert.Equal(LeaderboardRejectionReason.GameModeUnavailable, RecordRejectionReason(search));
    }

    [Fact]
    public void SearchLeaderboardPlayers_Entries_ReturnsSameEntriesInOrder()
    {
        RankingEntry[] rankingEntries = [_firstEntry, _secondEntry];
        _rankingService.SearchRanking(default!, default!, default).ReturnsForAnyArgs(rankingEntries);

        LeaderboardEntry[] entries = _leaderboardService.SearchLeaderboardPlayers(SessionToken, _searchTerm);

        Assert.Equal(_expectedEntries, SummarizeEntries(entries));
    }

    private static RankingPage CreatePage()
    {
        var paging = new RankingPaging(SecondPageIndex, PageCount, QualifiedPlayerCount);
        return new RankingPage([_firstEntry, _secondEntry], paging, _unrankedOwnEntry);
    }

    private static LeaderboardRejectionReason? RecordRejectionReason(Action operation)
    {
        Exception? exception = Record.Exception(operation);
        var rejection = exception as FaultException<LeaderboardRejectedFault>;
        return rejection?.Detail.Reason;
    }

    private static EntrySummary SummarizeEntry(LeaderboardEntry entry)
    {
        return (entry.Nickname, entry.FriendCode, entry.IconId, entry.PhotoId, entry.Position, entry.EloRating, entry.MatchesPlayed);
    }

    private static EntrySummary[] SummarizeEntries(LeaderboardEntry[] entries)
    {
        return
        [
            .. entries
                .Select(SummarizeEntry),
        ];
    }
}
