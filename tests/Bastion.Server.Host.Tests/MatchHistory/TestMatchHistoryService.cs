using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Contracts.Leaderboards;
using Bastion.Contracts.MatchHistory;
using Bastion.Contracts.Sessions;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.PlayedMatches;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.MatchHistory;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using Xunit;
using ContractEndReason = Bastion.Contracts.Matches.MatchEndReason;
using ContractResult = Bastion.Contracts.Matches.ParticipationResult;
using DomainEndReason = Bastion.Domain.Matches.MatchEndReason;
using EntrySummary = (
    Bastion.Contracts.Leaderboards.LeaderboardGameMode GameMode,
    bool IsRanked,
    Bastion.Contracts.Matches.ParticipationResult Result,
    byte Placement,
    Bastion.Contracts.Matches.MatchEndReason EndReason,
    short EloChange,
    System.DateTime StartedAt,
    System.DateTime EndedAt,
    string Rivals);

namespace Bastion.Server.Host.Tests.MatchHistory;

public sealed class TestMatchHistoryService
{
    private const string SessionToken = "open-session-token";
    private const int OwnAccountId = 7;
    private const int RivalAccountId = 9;
    private const string RivalNickname = "mar_rt";
    private const string RivalFriendCode = "MRT4KQ";
    private const byte ClassicGameModeId = 1;
    private const byte BoardSize = 9;
    private const byte TwoPlayers = 2;
    private const byte WallsPerPlayer = 10;
    private const byte ClockMinutes = 5;
    private const short StartingElo = 1000;
    private const int FirstPageIndex = 0;
    private const int SecondPageIndex = 1;
    private const int NegativePageIndex = -1;
    private const int ThreePages = 3;
    private const int OnePage = 1;
    private const short NoEloChange = 0;
    private const MatchHistoryModeFilter UnknownModeFilter = (MatchHistoryModeFilter)99;
    private const MatchHistoryEndFilter UnknownEndFilter = (MatchHistoryEndFilter)99;

    private static readonly DateTime _startedAt = new(2026, 12, 7, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _abandonedAt = new(2026, 12, 7, 18, 10, 0, DateTimeKind.Utc);
    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);

    private static readonly GameMode _classicMode = new()
    {
        GameModeId = ClassicGameModeId,
        Code = GameModeCode.Classic,
        BoardSize = BoardSize,
        PlayerCount = TwoPlayers,
        WallsPerPlayer = WallsPerPlayer,
        IsActive = true,
    };

    private readonly FakePlayedMatchService _playedMatchService = new();
    private readonly MatchHistoryService _matchHistoryService;

    public TestMatchHistoryService()
    {
        var clock = new FixedTimeProvider(_now);
        _matchHistoryService = new MatchHistoryService(_playedMatchService, clock);
    }

    public static TheoryData<MatchHistoryModeFilter, GameModeCode[]> ModeFilters => new()
    {
        { MatchHistoryModeFilter.Any, [] },
        { MatchHistoryModeFilter.Classic, [GameModeCode.Classic] },
        { MatchHistoryModeFilter.FourPlayers, [GameModeCode.FourPlayers] },
        { MatchHistoryModeFilter.Quick, [GameModeCode.Quick] },
    };

    public static TheoryData<MatchHistoryEndFilter, DomainEndReason[]> EndFilters => new()
    {
        { MatchHistoryEndFilter.Any, [] },
        { MatchHistoryEndFilter.Goal, [DomainEndReason.Goal] },
        { MatchHistoryEndFilter.Timeout, [DomainEndReason.Timeout] },
        { MatchHistoryEndFilter.Draw, [DomainEndReason.Draw] },
        { MatchHistoryEndFilter.Abandonment, [DomainEndReason.Abandonment, DomainEndReason.Resignation] },
    };

    [Theory]
    [MemberData(nameof(ModeFilters))]
    public void ListMatchHistory_ModeFilter_AsksForItsGameModes(
        MatchHistoryModeFilter modeFilter,
        GameModeCode[] expectedGameModes)
    {
        var selection = new MatchHistorySelection { GameMode = modeFilter };

        _matchHistoryService.ListMatchHistory(SessionToken, selection);

        Assert.Equal(expectedGameModes, _playedMatchService.ReceivedSelection.GameModes);
    }

    [Theory]
    [MemberData(nameof(EndFilters))]
    public void ListMatchHistory_EndFilter_AsksForItsEndReasons(
        MatchHistoryEndFilter endFilter,
        DomainEndReason[] expectedEndReasons)
    {
        var selection = new MatchHistorySelection { EndReason = endFilter };

        _matchHistoryService.ListMatchHistory(SessionToken, selection);

        Assert.Equal(expectedEndReasons, _playedMatchService.ReceivedSelection.EndReasons);
    }

    [Fact]
    public void ListMatchHistory_SecondPage_AsksWithSameTokenPageAndClockTime()
    {
        var selection = new MatchHistorySelection { PageIndex = SecondPageIndex };

        _matchHistoryService.ListMatchHistory(SessionToken, selection);

        Assert.Equal((SessionToken, SecondPageIndex, _now), SummarizeReceivedRequest());
    }

    [Fact]
    public void ListMatchHistory_NullSessionToken_ThrowsInvalidSessionFault()
    {
        var selection = new MatchHistorySelection();

        Action listMatchHistory = () => _matchHistoryService.ListMatchHistory(null, selection);

        Assert.Throws<FaultException<InvalidSessionFault>>(listMatchHistory);
    }

    [Fact]
    public void ListMatchHistory_NullSelection_ThrowsInvalidSelectionRejection()
    {
        Action listMatchHistory = () => _matchHistoryService.ListMatchHistory(SessionToken, null);

        Assert.Equal(MatchHistoryRejectionReason.InvalidSelection, RecordRejectionReason(listMatchHistory));
    }

    [Fact]
    public void ListMatchHistory_NegativePageIndex_ThrowsInvalidSelectionRejection()
    {
        var selection = new MatchHistorySelection { PageIndex = NegativePageIndex };

        Action listMatchHistory = () => _matchHistoryService.ListMatchHistory(SessionToken, selection);

        Assert.Equal(MatchHistoryRejectionReason.InvalidSelection, RecordRejectionReason(listMatchHistory));
    }

    [Fact]
    public void ListMatchHistory_UnknownModeFilter_ThrowsInvalidSelectionRejection()
    {
        var selection = new MatchHistorySelection { GameMode = UnknownModeFilter };

        Action listMatchHistory = () => _matchHistoryService.ListMatchHistory(SessionToken, selection);

        Assert.Equal(MatchHistoryRejectionReason.InvalidSelection, RecordRejectionReason(listMatchHistory));
    }

    [Fact]
    public void ListMatchHistory_UnknownEndFilter_ThrowsInvalidSelectionRejection()
    {
        var selection = new MatchHistorySelection { EndReason = UnknownEndFilter };

        Action listMatchHistory = () => _matchHistoryService.ListMatchHistory(SessionToken, selection);

        Assert.Equal(MatchHistoryRejectionReason.InvalidSelection, RecordRejectionReason(listMatchHistory));
    }

    [Fact]
    public void ListMatchHistory_InvalidSession_ThrowsInvalidSessionFault()
    {
        _playedMatchService.Failure = new InvalidSessionException();
        var selection = new MatchHistorySelection();

        Action listMatchHistory = () => _matchHistoryService.ListMatchHistory(SessionToken, selection);

        Assert.Throws<FaultException<InvalidSessionFault>>(listMatchHistory);
    }

    [Fact]
    public void ListMatchHistory_GuestAccount_ThrowsGuestAccountRejection()
    {
        _playedMatchService.Failure = new GuestAccountException();
        var selection = new MatchHistorySelection();

        Action listMatchHistory = () => _matchHistoryService.ListMatchHistory(SessionToken, selection);

        Assert.Equal(MatchHistoryRejectionReason.GuestAccount, RecordRejectionReason(listMatchHistory));
    }

    [Fact]
    public void ListMatchHistory_DatabaseFailure_ThrowsUntypedFault()
    {
        _playedMatchService.Failure = new FakeDbException();
        var selection = new MatchHistorySelection();

        Action listMatchHistory = () => _matchHistoryService.ListMatchHistory(SessionToken, selection);

        Assert.Throws<FaultException>(listMatchHistory);
    }

    [Fact]
    public void ListMatchHistory_DatabaseFailure_KeepsDatabaseMessageOut()
    {
        _playedMatchService.Failure = new FakeDbException();
        var selection = new MatchHistorySelection();
        Action listMatchHistory = () => _matchHistoryService.ListMatchHistory(SessionToken, selection);

        Exception? exception = Record.Exception(listMatchHistory);

        Assert.DoesNotContain(FakeDbException.UnreachableDatabaseMessage, exception?.Message);
    }

    [Fact]
    public void ListMatchHistory_ApplicationPage_ReturnsSamePageNumbers()
    {
        _playedMatchService.PageAnswer = new PlayedMatchPage([], SecondPageIndex, ThreePages);
        var selection = new MatchHistorySelection();

        MatchHistoryPage page = _matchHistoryService.ListMatchHistory(SessionToken, selection);

        Assert.Equal((SecondPageIndex, ThreePages), (page.PageIndex, page.PageCount));
    }

    [Fact]
    public void ListMatchHistory_RivalAbandonedRankedMatch_ReturnsWonEntryAgainstRival()
    {
        Match match = StartMatchAbandonedByRival(Match.StartRanked);
        match.Rate();
        AnswerWithMatch(match);
        short finalElo = match.GetParticipation(OwnAccountId).FinalElo ?? StartingElo;
        short expectedEloChange = (short)(finalElo - StartingElo);
        var selection = new MatchHistorySelection();
        EntrySummary expectedEntry = (
            LeaderboardGameMode.Classic,
            true,
            ContractResult.Won,
            MatchHistoryEntry.NoPlacement,
            ContractEndReason.Abandonment,
            expectedEloChange,
            _startedAt,
            _abandonedAt,
            $"{RivalNickname}#{RivalFriendCode}");

        MatchHistoryPage page = _matchHistoryService.ListMatchHistory(SessionToken, selection);

        Assert.Equal(expectedEntry, SummarizeFirstEntry(page));
    }

    [Fact]
    public void ListMatchHistory_RivalAbandonedPrivateMatch_ReturnsUnrankedEntryWithoutElo()
    {
        Match match = StartMatchAbandonedByRival(Match.StartPrivate);
        AnswerWithMatch(match);
        var selection = new MatchHistorySelection();

        MatchHistoryPage page = _matchHistoryService.ListMatchHistory(SessionToken, selection);

        Assert.Equal((false, NoEloChange), ReadFirstEntryRating(page));
    }

    private static MatchHistoryRejectionReason? RecordRejectionReason(Action listMatchHistory)
    {
        Exception? exception = Record.Exception(listMatchHistory);
        var rejection = exception as FaultException<MatchHistoryRejectedFault>;
        return rejection?.Detail.Reason;
    }

    private static Match StartMatchAbandonedByRival(
        Func<MatchFormat, IReadOnlyList<MatchEntrant>, DateTime, Match> startMatch)
    {
        var format = new MatchFormat(_classicMode, ClockMinutes);
        MatchEntrant[] entrants =
        [
            new(OwnAccountId, StartingElo),
            new(RivalAccountId, StartingElo),
        ];
        Match match = startMatch(format, entrants, _startedAt);
        match.Abandon(RivalAccountId, _abandonedAt);
        return match;
    }

    private static MatchHistoryEntry ReadFirstEntry(MatchHistoryPage page)
    {
        MatchHistoryEntry[] entries = page.Entries ?? [];
        return entries.First();
    }

    private static (bool, short) ReadFirstEntryRating(MatchHistoryPage page)
    {
        MatchHistoryEntry entry = ReadFirstEntry(page);
        return (entry.IsRanked, entry.EloChange);
    }

    private static EntrySummary SummarizeFirstEntry(MatchHistoryPage page)
    {
        MatchHistoryEntry entry = ReadFirstEntry(page);
        MatchHistoryRival[] rivals = entry.Rivals ?? [];
        IEnumerable<string> rivalNames = rivals
            .Select(rival => $"{rival.Nickname}#{rival.FriendCode}");
        string rivalSummary = string.Join(", ", rivalNames);
        return (
            entry.GameMode,
            entry.IsRanked,
            entry.Result,
            entry.Placement,
            entry.EndReason,
            entry.EloChange,
            entry.StartedAt,
            entry.EndedAt,
            rivalSummary);
    }

    private (string, int, DateTime) SummarizeReceivedRequest()
    {
        return (
            _playedMatchService.ReceivedSessionToken,
            _playedMatchService.ReceivedSelection.PageIndex,
            _playedMatchService.ReceivedNow);
    }

    private void AnswerWithMatch(Match match)
    {
        Participation ownParticipation = match.GetParticipation(OwnAccountId);
        var rival = new PlayerIdentity(RivalAccountId, RivalNickname, RivalFriendCode);
        var playedMatch = new PlayedMatch(match, ownParticipation, [rival]);
        var entry = new PlayedMatchEntry(playedMatch, GameModeCode.Classic);
        _playedMatchService.PageAnswer = new PlayedMatchPage([entry], FirstPageIndex, OnePage);
    }
}
