using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.Ranking;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using Bastion.Server.Application.Tests.GameModes;
using Xunit;

namespace Bastion.Server.Application.Tests.Ranking;

public sealed class TestRankingService
{
    private const string Token = "luis-token";
    private const string UnknownToken = "unknown-token";
    private const int AccountId = 3;
    private const string Nickname = "luis_quo";
    private const string FriendCode = "QU7K2P";
    private const int OtherAccountId = 4;
    private const string OtherNickname = "marta_muros";
    private const string OtherFriendCode = "MA3R7T";
    private const string OtherNicknamePrefix = "mar";
    private const string ShortPrefix = "ma";
    private const int FirstFillerAccountId = 1000;
    private const string FillerNicknamePrefix = "player_";
    private const string FillerFriendCode = "AB2CD9";
    private const short FillerEloChange = 0;
    private const int DaysAgo = 1;
    private const int MatchesShortOfQualifying = RankingPolicy.MinimumQualifyingMatches - 1;
    private const int NoMatches = 0;
    private const int FirstPage = 0;
    private const int SecondPage = 1;
    private const int PageBeyondLast = 5;
    private const int TwoPages = 2;
    private const int TwoFillers = 2;
    private const int ThreeFillers = 3;
    private const int FillersOnTwoPages = RankingService.PageSize + TwoFillers;
    private const int FirstPositionOfSecondPage = RankingService.PageSize + 1;
    private const int ThirdPosition = 3;
    private const int NoSaves = 0;

    private static readonly DateTime _now = new DateTime(2026, 11, 27, 20, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _matchEndedAt = _now.AddDays(-DaysAgo);
    private static readonly GameMode _classic = GameModeSampleFactory.CreateClassic();
    private static readonly GameMode _quick = GameModeSampleFactory.CreateQuick();
    private static readonly PlayerIdentity _caller = new PlayerIdentity(AccountId, Nickname, FriendCode);

    private static readonly PlayerIdentity _otherPlayer = new PlayerIdentity(
        OtherAccountId,
        OtherNickname,
        OtherFriendCode);

    private static readonly RankingSelection _classicFirstPage = new RankingSelection(
        GameModeCode.Classic,
        RankingScope.Global,
        FirstPage);

    private static readonly RankingSelection _quickFirstPage = new RankingSelection(
        GameModeCode.Quick,
        RankingScope.Global,
        FirstPage);

    private static readonly RankingSearchTerm _classicSearchTerm = new RankingSearchTerm(
        GameModeCode.Classic,
        OtherNicknamePrefix);

    private static readonly RankingSearchTerm _quickSearchTerm = new RankingSearchTerm(
        GameModeCode.Quick,
        OtherNicknamePrefix);

    private static readonly EloSummary _startingEloSummary = new EloSummary(ModeStatistic.DefaultEloRating, NoMatches);
    private static readonly int[] _firstThreePositions = [1, 2, 3];
    private static readonly int[] _otherAndCallerAccountIds = [OtherAccountId, AccountId];

    private readonly FakeUnitOfWork _unitOfWork = new FakeUnitOfWork();
    private readonly FakeSessionVerifier _sessionVerifier = new FakeSessionVerifier();
    private readonly FakeMatchRepository _matchRepository = new FakeMatchRepository();
    private readonly RankingService _rankingService;

    public TestRankingService()
    {
        _rankingService = new RankingService(_unitOfWork, _sessionVerifier, _matchRepository);
    }

    [Fact]
    public void ListRankingPage_InvalidSession_ThrowsInvalidSessionException()
    {
        Action listRankingPage = () => _rankingService.ListRankingPage(UnknownToken, _classicFirstPage, _now);

        Assert.Throws<InvalidSessionException>(listRankingPage);
    }

    [Fact]
    public void ListRankingPage_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(Token);
        Action listRankingPage = () => _rankingService.ListRankingPage(Token, _classicFirstPage, _now);

        Assert.Throws<GuestAccountException>(listRankingPage);
    }

    [Fact]
    public void ListRankingPage_InactiveGameMode_RejectsGameModeUnavailable()
    {
        _sessionVerifier.Add(Token, _caller);
        Action listRankingPage = () => _rankingService.ListRankingPage(Token, _quickFirstPage, _now);

        Exception? exception = Record.Exception(listRankingPage);

        var rejection = exception as RankingRejectedException;
        Assert.Equal(RankingRejection.GameModeUnavailable, rejection?.Rejection);
    }

    [Fact]
    public void ListRankingPage_QualifiedPlayers_NumbersPositionsFromOne()
    {
        AddCallerAndQualifiedFillers(ThreeFillers);

        RankingPage page = _rankingService.ListRankingPage(Token, _classicFirstPage, _now);

        IEnumerable<int> positions = page.Entries.Select(entry => entry.Position);
        Assert.Equal(_firstThreePositions, positions);
    }

    [Fact]
    public void ListRankingPage_SecondPage_ContinuesNumbering()
    {
        AddCallerAndQualifiedFillers(FillersOnTwoPages);
        var selection = new RankingSelection(GameModeCode.Classic, RankingScope.Global, SecondPage);

        RankingPage page = _rankingService.ListRankingPage(Token, selection, _now);

        RankingEntry first = page.Entries[0];
        Assert.Equal(FirstPositionOfSecondPage, first.Position);
    }

    [Fact]
    public void ListRankingPage_PageBeyondLast_ListsLastPage()
    {
        AddCallerAndQualifiedFillers(FillersOnTwoPages);
        var selection = new RankingSelection(GameModeCode.Classic, RankingScope.Global, PageBeyondLast);
        var expectedPaging = new RankingPaging(SecondPage, TwoPages, FillersOnTwoPages);

        RankingPage page = _rankingService.ListRankingPage(Token, selection, _now);

        Assert.Equal(expectedPaging, page.Paging);
    }

    [Fact]
    public void ListRankingPage_QualifiedCaller_ReturnsOwnPosition()
    {
        AddCallerAndQualifiedFillers(TwoFillers);
        AddQualifiedPlayer(_caller);

        RankingPage page = _rankingService.ListRankingPage(Token, _classicFirstPage, _now);

        Assert.Equal(ThirdPosition, page.OwnEntry.Position);
    }

    [Fact]
    public void ListRankingPage_CallerWithFewMatches_ReturnsNoPosition()
    {
        _sessionVerifier.Add(Token, _caller);
        AddStoredStatistic(AccountId, MatchesShortOfQualifying);

        RankingPage page = _rankingService.ListRankingPage(Token, _classicFirstPage, _now);

        Assert.Equal(RankingEntry.NoPosition, page.OwnEntry.Position);
    }

    [Fact]
    public void ListRankingPage_CallerWithoutStatistic_ReturnsStartingEloSummary()
    {
        _sessionVerifier.Add(Token, _caller);

        RankingPage page = _rankingService.ListRankingPage(Token, _classicFirstPage, _now);

        Assert.Equal(_startingEloSummary, page.OwnEntry.EloSummary);
    }

    [Fact]
    public void ListRankingPage_FriendsScope_RestrictsToFriendsAndCaller()
    {
        _sessionVerifier.Add(Token, _caller);
        var friendSummary = new FriendSummary(_otherPlayer, lastSeenAt: null);
        _unitOfWork.FriendshipRepository.AddFriendSummary(AccountId, friendSummary);
        var selection = new RankingSelection(GameModeCode.Classic, RankingScope.Friends, FirstPage);

        _rankingService.ListRankingPage(Token, selection, _now);

        RankingFilter countedFilter = _unitOfWork.ModeStatisticRepository.LastCountedFilter;
        Assert.Equal(_otherAndCallerAccountIds, countedFilter.FriendAndOwnAccountIds);
    }

    [Fact]
    public void ListRankingPage_GlobalScope_IsNotFriendsOnly()
    {
        _sessionVerifier.Add(Token, _caller);

        _rankingService.ListRankingPage(Token, _classicFirstPage, _now);

        RankingFilter countedFilter = _unitOfWork.ModeStatisticRepository.LastCountedFilter;
        Assert.False(countedFilter.IsFriendsOnly);
    }

    [Fact]
    public void ListRankingPage_QuickMode_FiltersQuickGameMode()
    {
        _sessionVerifier.Add(Token, _caller);
        _matchRepository.ActiveGameMode = _quick;

        _rankingService.ListRankingPage(Token, _quickFirstPage, _now);

        RankingFilter countedFilter = _unitOfWork.ModeStatisticRepository.LastCountedFilter;
        Assert.Equal(_quick.GameModeId, countedFilter.GameModeId);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public void ListRankingPage_EnglishOrSpanishNickname_ReturnsSameNickname(string nickname)
    {
        _sessionVerifier.Add(Token, _caller);
        var player = new PlayerIdentity(OtherAccountId, nickname, OtherFriendCode);
        AddQualifiedPlayer(player);

        RankingPage page = _rankingService.ListRankingPage(Token, _classicFirstPage, _now);

        RankingEntry first = page.Entries[0];
        Assert.Equal(nickname, first.Player.Nickname);
    }

    [Fact]
    public void ListRankingPage_QualifiedPlayers_SavesNothing()
    {
        AddCallerAndQualifiedFillers(ThreeFillers);

        _rankingService.ListRankingPage(Token, _classicFirstPage, _now);

        Assert.Equal(NoSaves, _unitOfWork.SaveCount);
    }

    [Fact]
    public void SearchRanking_InvalidSession_ThrowsInvalidSessionException()
    {
        Action searchRanking = () => _rankingService.SearchRanking(UnknownToken, _classicSearchTerm, _now);

        Assert.Throws<InvalidSessionException>(searchRanking);
    }

    [Fact]
    public void SearchRanking_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(Token);
        Action searchRanking = () => _rankingService.SearchRanking(Token, _classicSearchTerm, _now);

        Assert.Throws<GuestAccountException>(searchRanking);
    }

    [Fact]
    public void SearchRanking_InactiveGameMode_RejectsGameModeUnavailable()
    {
        _sessionVerifier.Add(Token, _caller);
        Action searchRanking = () => _rankingService.SearchRanking(Token, _quickSearchTerm, _now);

        Exception? exception = Record.Exception(searchRanking);

        var rejection = exception as RankingRejectedException;
        Assert.Equal(RankingRejection.GameModeUnavailable, rejection?.Rejection);
    }

    [Fact]
    public void SearchRanking_ShortText_ReturnsEmptyList()
    {
        _sessionVerifier.Add(Token, _caller);
        AddQualifiedPlayer(_otherPlayer);
        var searchTerm = new RankingSearchTerm(GameModeCode.Classic, ShortPrefix);

        IReadOnlyList<RankingEntry> entries = _rankingService.SearchRanking(Token, searchTerm, _now);

        Assert.Empty(entries);
    }

    [Fact]
    public void SearchRanking_QualifiedPlayer_ReturnsGlobalPosition()
    {
        AddCallerAndQualifiedFillers(TwoFillers);
        AddQualifiedPlayer(_otherPlayer);

        IReadOnlyList<RankingEntry> entries = _rankingService.SearchRanking(Token, _classicSearchTerm, _now);

        RankingEntry first = entries[0];
        Assert.Equal(ThirdPosition, first.Position);
    }

    [Fact]
    public void SearchRanking_UnqualifiedPlayer_ReturnsNoPosition()
    {
        _sessionVerifier.Add(Token, _caller);
        _unitOfWork.AccountRepository.AddPlayerIdentity(_otherPlayer);
        AddStoredStatistic(OtherAccountId, MatchesShortOfQualifying);

        IReadOnlyList<RankingEntry> entries = _rankingService.SearchRanking(Token, _classicSearchTerm, _now);

        RankingEntry first = entries[0];
        Assert.Equal(RankingEntry.NoPosition, first.Position);
    }

    [Theory]
    [InlineData("rival_one", "riv")]
    [InlineData("peón_ñandú", "peó")]
    public void SearchRanking_EnglishOrSpanishNickname_ReturnsSameNickname(string nickname, string prefix)
    {
        _sessionVerifier.Add(Token, _caller);
        var player = new PlayerIdentity(OtherAccountId, nickname, OtherFriendCode);
        AddQualifiedPlayer(player);
        var searchTerm = new RankingSearchTerm(GameModeCode.Classic, prefix);

        IReadOnlyList<RankingEntry> entries = _rankingService.SearchRanking(Token, searchTerm, _now);

        RankingEntry first = entries[0];
        Assert.Equal(nickname, first.Player.Nickname);
    }

    private void AddCallerAndQualifiedFillers(int fillerCount)
    {
        _sessionVerifier.Add(Token, _caller);
        for (int fillerIndex = 0; fillerIndex < fillerCount; fillerIndex++)
        {
            int fillerAccountId = FirstFillerAccountId + fillerIndex;
            string fillerNickname = $"{FillerNicknamePrefix}{fillerIndex}";
            var filler = new PlayerIdentity(fillerAccountId, fillerNickname, FillerFriendCode);
            AddQualifiedPlayer(filler);
        }
    }

    private void AddQualifiedPlayer(PlayerIdentity player)
    {
        ModeStatistic statistic = CreateStatistic(player.AccountId, RankingPolicy.MinimumQualifyingMatches);
        _unitOfWork.AccountRepository.AddPlayerIdentity(player);
        _unitOfWork.ModeStatisticRepository.AddQualifiedStatistic(statistic);
        _matchRepository.StoredModeStatistics.Add(statistic);
    }

    private static ModeStatistic CreateStatistic(int accountId, int matchesPlayed)
    {
        var statistic = ModeStatistic.StartFor(accountId, _classic.GameModeId);
        for (int matchIndex = 0; matchIndex < matchesPlayed; matchIndex++)
        {
            statistic.RecordMatch(ParticipationResult.Won, FillerEloChange, _matchEndedAt);
        }

        return statistic;
    }

    private void AddStoredStatistic(int accountId, int matchesPlayed)
    {
        ModeStatistic statistic = CreateStatistic(accountId, matchesPlayed);
        _matchRepository.StoredModeStatistics.Add(statistic);
    }
}
