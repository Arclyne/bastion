using System;
using Bastion.Domain.Common;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matchmaking;
using Bastion.Domain.Rooms;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using Bastion.Server.Application.Tests.GameModes;
using Xunit;

namespace Bastion.Server.Application.Tests.Matchmaking;

public sealed class TestMatchSearchService
{
    private const int AccountId = 7;
    private const string Nickname = "marta_muros";
    private const string Token = "marta-token";
    private const string UnknownToken = "unknown-token";
    private const int RepeatedStartMinutes = 10;
    private const int RoomId = 1;
    private const string RoomCode = "K7MTQ3";
    private const byte PrivateRoomClockMinutes = 10;
    private const byte FourMinutes = 4;
    private const int RivalAccountId = 8;
    private const string RivalNickname = "leo_peon";
    private const short StrongEloRating = 1300;

    private static readonly DateTime _now = new DateTime(2026, 11, 4, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _presenceCheckAt = _now.Add(MatchmakingPolicy.PresenceCheckInterval);
    private static readonly ConnectedPlayer _player = new ConnectedPlayer(AccountId, Nickname);
    private static readonly SearchChoice _classicChoice =
        new SearchChoice(GameModeCode.Classic, MatchmakingPolicy.DefaultClockMinutes);

    private readonly FakeSessionVerifier _sessionVerifier = new FakeSessionVerifier();
    private readonly MatchmakingQueue _matchmakingQueue = new MatchmakingQueue();
    private readonly FakeMatchmakingNotifier _matchmakingNotifier = new FakeMatchmakingNotifier();
    private readonly FakeMatchRepository _matchRepository = new FakeMatchRepository();
    private readonly RoomRegistry _roomRegistry;
    private readonly MatchSearchService _matchSearchService;

    public TestMatchSearchService()
    {
        var codeGenerator = new FakeRoomCodeGenerator();
        _roomRegistry = new RoomRegistry(codeGenerator);
        var playerActivity = new PlayerActivity(_matchmakingNotifier, _matchmakingQueue, _roomRegistry);
        var playerVerifier = new MatchmakingPlayerVerifier(_sessionVerifier, playerActivity, _matchRepository);
        _matchSearchService = new MatchSearchService(
            playerVerifier,
            _matchmakingQueue,
            _matchmakingNotifier,
            _matchRepository);
    }

    [Fact]
    public void StartSearch_InvalidSession_ThrowsInvalidSessionException()
    {
        Action start = () => _matchSearchService.StartSearch(UnknownToken, _classicChoice, _now);

        Assert.Throws<InvalidSessionException>(start);
    }

    [Fact]
    public void StartSearch_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(Token);
        Action start = () => _matchSearchService.StartSearch(Token, _classicChoice, _now);

        Assert.Throws<GuestAccountException>(start);
    }

    [Fact]
    public void StartSearch_PlayerWithoutNotifications_RejectsNotificationsUnavailable()
    {
        _sessionVerifier.Add(Token, _player);
        Action start = () => _matchSearchService.StartSearch(Token, _classicChoice, _now);

        Exception? exception = Record.Exception(start);

        var rejection = exception as SearchRejectedException;
        Assert.Equal(SearchRejection.NotificationsUnavailable, rejection?.Rejection);
    }

    [Fact]
    public void StartSearch_PlayerWithUnfinishedMatch_RejectsUnfinishedMatch()
    {
        AddPlayer();
        _matchRepository.AccountIdsWithUnfinishedParticipation.Add(AccountId);
        Action start = () => _matchSearchService.StartSearch(Token, _classicChoice, _now);

        Exception? exception = Record.Exception(start);

        var rejection = exception as SearchRejectedException;
        Assert.Equal(SearchRejection.UnfinishedMatch, rejection?.Rejection);
    }

    [Fact]
    public void StartSearch_PlayerInRoom_RejectsInRoom()
    {
        AddPlayer();
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        var settings = new RoomSettings(classicMode, classicMode.WallsPerPlayer, PrivateRoomClockMinutes);
        var identity = new RoomIdentity(RoomId, RoomCode);
        var host = new RoomMember(AccountId, Nickname);
        var room = new WaitingRoom(identity, settings, host);
        _roomRegistry.TryOpen(room);
        Action start = () => _matchSearchService.StartSearch(Token, _classicChoice, _now);

        Exception? exception = Record.Exception(start);

        var rejection = exception as SearchRejectedException;
        Assert.Equal(SearchRejection.InRoom, rejection?.Rejection);
    }

    [Fact]
    public void StartSearch_ClockNotOffered_RejectsInvalidChoice()
    {
        AddPlayer();
        var choice = new SearchChoice(GameModeCode.Classic, FourMinutes);
        Action start = () => _matchSearchService.StartSearch(Token, choice, _now);

        Exception? exception = Record.Exception(start);

        var rejection = exception as SearchRejectedException;
        Assert.Equal(SearchRejection.InvalidChoice, rejection?.Rejection);
    }

    [Fact]
    public void StartSearch_ClockNotOffered_DoesNotJoinQueue()
    {
        AddPlayer();
        var choice = new SearchChoice(GameModeCode.Classic, FourMinutes);
        Action start = () => _matchSearchService.StartSearch(Token, choice, _now);

        Record.Exception(start);

        Assert.False(_matchmakingQueue.IsSearching(AccountId));
    }

    [Fact]
    public void StartSearch_SubscribedPlayer_JoinsQueue()
    {
        AddPlayer();

        _matchSearchService.StartSearch(Token, _classicChoice, _now);

        bool isSearching = _matchmakingQueue.IsSearching(AccountId);
        Assert.True(isSearching);
    }

    [Fact]
    public void StartSearch_PlayerAlreadySearching_KeepsFirstSearch()
    {
        AddSearchingPlayer();
        DateTime repeatedStartAt = _now.AddMinutes(RepeatedStartMinutes);

        _matchSearchService.StartSearch(Token, _classicChoice, repeatedStartAt);

        Lookup<DateTime> foundSearchStart = _matchmakingQueue.FindSearchStart(AccountId);
        DateTime searchStart = foundSearchStart.GetValue();
        Assert.Equal(_now, searchStart);
    }

    [Fact]
    public void StartSearch_PlayerWithStoredElo_SearchesWithThatElo()
    {
        _matchRepository.EloRatingsByAccountId[AccountId] = StrongEloRating;
        AddSearchingPlayer();
        var rivalSearch = new MatchSearch(
            RivalAccountId,
            RivalNickname,
            ModeStatistic.DefaultEloRating,
            _classicChoice,
            _now);
        _matchmakingQueue.TryAdd(rivalSearch);

        QueueReview review = _matchmakingQueue.Review(_now);

        Assert.Empty(review.Pairings);
    }

    [Fact]
    public void CancelSearch_SearchingPlayer_NotifiesCancelled()
    {
        AddSearchingPlayer();

        _matchSearchService.CancelSearch(Token, _now);

        SearchEndReason reason = _matchmakingNotifier.EndReasonsByAccountId[AccountId];
        Assert.Equal(SearchEndReason.Cancelled, reason);
    }

    [Fact]
    public void CancelSearch_PlayerNotSearching_NotifiesNothing()
    {
        AddPlayer();

        _matchSearchService.CancelSearch(Token, _now);

        Assert.Empty(_matchmakingNotifier.EndReasonsByAccountId);
    }

    [Fact]
    public void ConfirmPresence_PlayerAwaitingPresence_StopsAwaitingPresence()
    {
        AddSearchingPlayer();
        _matchmakingQueue.Review(_presenceCheckAt);

        _matchSearchService.ConfirmPresence(Token, _presenceCheckAt);

        bool isAwaitingPresence = _matchmakingQueue.IsAwaitingPresence(AccountId);
        Assert.False(isAwaitingPresence);
    }

    private void AddSearchingPlayer()
    {
        AddPlayer();
        _matchSearchService.StartSearch(Token, _classicChoice, _now);
    }

    private void AddPlayer()
    {
        _sessionVerifier.Add(Token, _player);
        _matchmakingNotifier.SubscribedAccountIds.Add(AccountId);
    }
}
