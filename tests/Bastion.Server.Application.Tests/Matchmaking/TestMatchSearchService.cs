using System;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matchmaking;
using Bastion.Domain.Profiles;
using Bastion.Domain.Rooms;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Application.Matchmaking.Search;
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
    private const string RivalToken = "leo-token";
    private const byte ChosenIconId = 3;
    private const int RepeatedStartMinutes = 10;
    private const int RoomId = 1;
    private const string RoomCode = "K7MTQ3";
    private const byte PrivateRoomClockMinutes = 10;
    private const byte FourMinutes = 4;
    private const int OtherSessionId = 2;
    private const int RivalAccountId = 8;
    private const string RivalNickname = "leo_peon";
    private const short StrongEloRating = 1300;

    private static readonly DateTime _now = new(2026, 11, 4, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _presenceCheckAt = _now.Add(MatchmakingPolicy.PresenceCheckInterval);
    private static readonly ConnectedPlayer _player = new(AccountId, Nickname);

    private static readonly SearchChoice _classicChoice =
        new(GameModeCode.Classic, MatchmakingPolicy.DefaultClockMinutes);

    private readonly FakeSessionVerifier _sessionVerifier = new();
    private readonly MatchmakingPool _matchmakingPool = new();
    private readonly FakePlayingDevice _playingDevice = new();
    private readonly FakeMatchRepository _matchRepository = new();
    private readonly RoomRegistry _roomRegistry;
    private readonly MatchSearchService _matchSearchService;

    public TestMatchSearchService()
    {
        var codeGenerator = new FakeRoomCodeGenerator();
        _roomRegistry = new RoomRegistry(codeGenerator);
        var playerVerifier = new MatchmakingPlayerVerifier(
            _sessionVerifier,
            _matchRepository,
            _playingDevice,
            _roomRegistry);
        _matchSearchService = new MatchSearchService(
            _sessionVerifier,
            playerVerifier,
            _matchmakingPool,
            _matchRepository,
            _playingDevice);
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
    public void StartSearch_OnlyOtherDeviceConnected_RejectsNotificationsUnavailable()
    {
        _sessionVerifier.Add(Token, _player);
        var otherSession = new PlayerSession(OtherSessionId, AccountId);
        _playingDevice.ConnectedSessions.Add(otherSession);
        Action start = () => _matchSearchService.StartSearch(Token, _classicChoice, _now);

        Exception? exception = Record.Exception(start);

        var rejection = exception as SearchRejectedException;
        Assert.Equal(SearchRejection.NotificationsUnavailable, rejection?.Rejection);
    }

    [Fact]
    public void StartSearch_SubscribedPlayer_PlaysFromThatDevice()
    {
        AddPlayer();

        _matchSearchService.StartSearch(Token, _classicChoice, _now);

        var expectedSession = new PlayerSession(FakeSessionVerifier.OnlySessionId, AccountId);
        Assert.Equal([expectedSession], _playingDevice.TakenBySessions);
    }

    [Fact]
    public void StartSearch_RejectedSearch_KeepsThePlayingDevice()
    {
        AddPlayer();
        var choice = new SearchChoice(GameModeCode.Classic, FourMinutes);
        Action start = () => _matchSearchService.StartSearch(Token, choice, _now);

        Record.Exception(start);

        Assert.Empty(_playingDevice.TakenBySessions);
    }

    [Fact]
    public void StartSearch_PlayerInRoom_RejectsInRoom()
    {
        AddPlayer();
        OpenRoom();
        Action start = () => _matchSearchService.StartSearch(Token, _classicChoice, _now);

        Exception? exception = Record.Exception(start);

        var rejection = exception as SearchRejectedException;
        Assert.Equal(SearchRejection.InRoom, rejection?.Rejection);
    }

    [Fact]
    public void StartSearch_PlayerWithAnIcon_ShowsItToTheRival()
    {
        var avatar = new ProfileAvatar(ChosenIconId, string.Empty);
        AddRival(avatar);
        AddPlayer();
        _matchSearchService.StartSearch(RivalToken, _classicChoice, _now);

        _matchSearchService.StartSearch(Token, _classicChoice, _now);

        PoolReview review = _matchmakingPool.Review(_now);
        Assert.Equal(avatar, review.Pairings.Single().Players.Single(IsRival).Avatar);
    }

    [Fact]
    public void StartSearch_PlayerInRoom_DoesNotMoveThePlay()
    {
        AddPlayer();
        OpenRoom();
        Action start = () => _matchSearchService.StartSearch(Token, _classicChoice, _now);

        _ = Record.Exception(start);

        Assert.Empty(_playingDevice.TakenBySessions);
    }

    [Fact]
    public void StartSearch_PlayerWithUnfinishedMatch_DoesNotMoveThePlay()
    {
        AddPlayer();
        StartMatch();
        Action start = () => _matchSearchService.StartSearch(Token, _classicChoice, _now);

        _ = Record.Exception(start);

        Assert.Empty(_playingDevice.TakenBySessions);
    }

    [Fact]
    public void StartSearch_PlayerWithoutNotifications_DoesNotMoveThePlay()
    {
        _sessionVerifier.Add(Token, _player);
        Action start = () => _matchSearchService.StartSearch(Token, _classicChoice, _now);

        _ = Record.Exception(start);

        Assert.Empty(_playingDevice.TakenBySessions);
    }

    [Fact]
    public void StartSearch_ConnectionDropsMeanwhile_RejectsNotificationsUnavailable()
    {
        AddPlayer();
        _playingDevice.PlayMoved = _playingDevice.ConnectedSessions.Clear;
        Action start = () => _matchSearchService.StartSearch(Token, _classicChoice, _now);

        Exception? exception = Record.Exception(start);

        var rejection = exception as SearchRejectedException;
        Assert.Equal(SearchRejection.NotificationsUnavailable, rejection?.Rejection);
    }

    [Fact]
    public void StartSearch_ConnectionDropsMeanwhile_LeavesNobodyInThePool()
    {
        AddPlayer();
        _playingDevice.PlayMoved = _playingDevice.ConnectedSessions.Clear;
        Action start = () => _matchSearchService.StartSearch(Token, _classicChoice, _now);

        _ = Record.Exception(start);

        Assert.False(_matchmakingPool.IsSearching(AccountId));
    }

    [Fact]
    public void StartSearch_RoomOpenedMeanwhile_RejectsInRoom()
    {
        AddPlayer();
        _playingDevice.PlayMoved = OpenRoom;
        Action start = () => _matchSearchService.StartSearch(Token, _classicChoice, _now);

        Exception? exception = Record.Exception(start);

        var rejection = exception as SearchRejectedException;
        Assert.Equal(SearchRejection.InRoom, rejection?.Rejection);
    }

    [Fact]
    public void StartSearch_RoomOpenedMeanwhile_LeavesNobodyInThePool()
    {
        AddPlayer();
        _playingDevice.PlayMoved = OpenRoom;
        Action start = () => _matchSearchService.StartSearch(Token, _classicChoice, _now);

        _ = Record.Exception(start);

        Assert.False(_matchmakingPool.IsSearching(AccountId));
    }

    [Fact]
    public void StartSearch_MatchCreatedMeanwhile_RejectsUnfinishedMatch()
    {
        AddPlayer();
        _playingDevice.PlayMoved = StartMatch;
        Action start = () => _matchSearchService.StartSearch(Token, _classicChoice, _now);

        Exception? exception = Record.Exception(start);

        var rejection = exception as SearchRejectedException;
        Assert.Equal(SearchRejection.UnfinishedMatch, rejection?.Rejection);
    }

    [Fact]
    public void StartSearch_SecondCheckFails_LeavesNobodyInThePool()
    {
        AddPlayer();
        _playingDevice.PlayMoved = BreakTheDatabase;
        Action start = () => _matchSearchService.StartSearch(Token, _classicChoice, _now);

        _ = Record.Exception(start);

        Assert.False(_matchmakingPool.IsSearching(AccountId));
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
    public void StartSearch_ClockNotOffered_DoesNotJoinPool()
    {
        AddPlayer();
        var choice = new SearchChoice(GameModeCode.Classic, FourMinutes);
        Action start = () => _matchSearchService.StartSearch(Token, choice, _now);

        _ = Record.Exception(start);

        Assert.False(_matchmakingPool.IsSearching(AccountId));
    }

    [Fact]
    public void StartSearch_SubscribedPlayer_JoinsPool()
    {
        AddPlayer();

        _matchSearchService.StartSearch(Token, _classicChoice, _now);

        bool isSearching = _matchmakingPool.IsSearching(AccountId);
        Assert.True(isSearching);
    }

    [Fact]
    public void StartSearch_PlayerAlreadySearching_KeepsFirstSearch()
    {
        AddSearchingPlayer();
        DateTime repeatedStartAt = _now.AddMinutes(RepeatedStartMinutes);

        _matchSearchService.StartSearch(Token, _classicChoice, repeatedStartAt);

        Lookup<DateTime> foundSearchStart = _matchmakingPool.FindSearchStart(AccountId);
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
        _matchmakingPool.Place(rivalSearch);

        PoolReview review = _matchmakingPool.Review(_now);

        Assert.Empty(review.Pairings);
    }

    [Fact]
    public void CancelSearch_SearchingPlayer_LeavesThePool()
    {
        AddSearchingPlayer();

        _matchSearchService.CancelSearch(Token, _now);

        Assert.False(_matchmakingPool.IsSearching(AccountId));
    }

    [Fact]
    public void CancelSearch_SearchMovedToAnotherDevice_KeepsTheSearch()
    {
        AddSearchingPlayer();
        MoveToAnotherDevice();

        _matchSearchService.CancelSearch(Token, _now);

        Assert.True(_matchmakingPool.IsSearching(AccountId));
    }

    [Fact]
    public void ConfirmPresence_SearchMovedToAnotherDevice_KeepsAwaitingPresence()
    {
        AddSearchingPlayer();
        MoveToAnotherDevice();
        _matchmakingPool.Review(_presenceCheckAt);

        _matchSearchService.ConfirmPresence(Token, _presenceCheckAt);

        Assert.True(_matchmakingPool.IsAwaitingPresence(AccountId));
    }

    [Fact]
    public void CancelSearch_PlayerNotSearching_ThrowsNothing()
    {
        AddPlayer();
        Action cancelSearch = () => _matchSearchService.CancelSearch(Token, _now);

        Exception? exception = Record.Exception(cancelSearch);

        Assert.Null(exception);
    }

    [Fact]
    public void CancelSearch_InvalidSession_ThrowsInvalidSessionException()
    {
        Action cancelSearch = () => _matchSearchService.CancelSearch(UnknownToken, _now);

        Assert.Throws<InvalidSessionException>(cancelSearch);
    }

    [Fact]
    public void ConfirmPresence_PlayerAwaitingPresence_StopsAwaitingPresence()
    {
        AddSearchingPlayer();
        _matchmakingPool.Review(_presenceCheckAt);

        _matchSearchService.ConfirmPresence(Token, _presenceCheckAt);

        bool isAwaitingPresence = _matchmakingPool.IsAwaitingPresence(AccountId);
        Assert.False(isAwaitingPresence);
    }

    private void StartMatch()
    {
        _matchRepository.AccountIdsWithUnfinishedParticipation.Add(AccountId);
    }

    private void BreakTheDatabase()
    {
        _matchRepository.UnfinishedParticipationFailure = new MatchRepositoryException();
    }

    private void MoveToAnotherDevice()
    {
        var otherSession = new PlayerSession(OtherSessionId, AccountId);
        _playingDevice.MoveTo(otherSession);
    }

    private void AddSearchingPlayer()
    {
        AddPlayer();
        _matchSearchService.StartSearch(Token, _classicChoice, _now);
    }

    private void OpenRoom()
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        var settings = new RoomSettings(classicMode, classicMode.WallsPerPlayer, PrivateRoomClockMinutes);
        var identity = new RoomIdentity(RoomId, RoomCode);
        var host = new RoomMember(AccountId, Nickname);
        var room = new WaitingRoom(identity, settings, host);
        _roomRegistry.TryOpen(room);
    }

    private static bool IsRival(MatchSearch matchSearch)
    {
        return matchSearch.AccountId == RivalAccountId;
    }

    private void AddRival(ProfileAvatar avatar)
    {
        var rival = new ConnectedPlayer(RivalAccountId, RivalNickname)
        {
            Avatar = avatar,
        };
        _sessionVerifier.Add(RivalToken, rival);
        _playingDevice.Connect(RivalAccountId);
    }

    private void AddPlayer()
    {
        _sessionVerifier.Add(Token, _player);
        _playingDevice.Connect(AccountId);
    }
}
