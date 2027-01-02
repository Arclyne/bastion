using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matchmaking;
using Bastion.Domain.Profiles;
using Bastion.Domain.Rooms;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Matchmaking.Creation;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using Bastion.Server.Application.Tests.GameModes;
using Xunit;

namespace Bastion.Server.Application.Tests.Rooms;

public sealed class TestPrivateRoomService
{
    private const int HostAccountId = 7;
    private const string HostNickname = "marta_muros";
    private const string HostToken = "marta-token";
    private const int GuestAccountId = 8;
    private const string GuestNickname = "pedro_peon";
    private const byte GuestIconId = 7;
    private const string GuestPhotoId = "guest-photo";
    private const string GuestToken = "pedro-token";
    private const string UnregisteredNickname = "Guest#4821";
    private const int ThirdAccountId = 9;
    private const string ThirdNickname = "luis_quo";
    private const string ThirdToken = "luis-token";
    private const string UnknownToken = "unknown-token";
    private const string FirstCode = "K7MTQ3";
    private const string SecondCode = "P4XW92";
    private const string LowercaseFirstCode = "k7mtq3";
    private const string WrongCode = "AAAAAA";
    private const byte FiveMinuteClock = 5;
    private const byte TooManyWalls = RoomPolicy.MaximumWallsPerPlayer + 1;
    private const byte FewWalls = 4;
    private const short GuestEloRating = 1240;
    private const int FirstSeatIndex = 0;
    private const int SecondSeatIndex = 1;

    private static readonly DateTime _now = new(2026, 11, 5, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ConnectedPlayer _host = new(HostAccountId, HostNickname);
    private static readonly ProfileAvatar _guestAvatar = new(GuestIconId, GuestPhotoId);

    private static readonly ConnectedPlayer _guest = new(GuestAccountId, GuestNickname)
    {
        Avatar = _guestAvatar,
    };
    private static readonly ConnectedPlayer _third = new(ThirdAccountId, ThirdNickname);

    private static readonly SearchChoice _classicChoice =
        new(GameModeCode.Classic, MatchmakingPolicy.DefaultClockMinutes);

    private readonly FakeSessionVerifier _sessionVerifier = new();
    private readonly FakeMatchmakingNotifier _matchmakingNotifier = new();
    private readonly FakePlayingDevice _playingDevice = new();
    private readonly MatchmakingPool _matchmakingPool = new();
    private readonly FakeMatchRepository _matchRepository = new();
    private readonly FakeRoomCodeGenerator _codeGenerator = new();
    private readonly FakeRoomRepository _roomRepository = new();
    private readonly FakeRoomNotifier _roomNotifier = new();
    private readonly FakeTurnOrderShuffler _turnOrderShuffler = new();
    private readonly RoomRegistry _roomRegistry;
    private readonly PrivateRoomService _privateRoomService;

    public TestPrivateRoomService()
    {
        _roomRegistry = new RoomRegistry(_codeGenerator);
        var playerVerifier = new RoomPlayerVerifier(
            _sessionVerifier,
            _matchRepository,
            _matchmakingNotifier,
            _matchmakingPool,
            _roomRegistry,
            _playingDevice);
        var matchCreator = new PrivateMatchCreator(_matchRepository, _roomRepository, _turnOrderShuffler);
        var roomKeeper = new RoomKeeper(
            _roomRegistry,
            _roomRepository,
            _roomNotifier,
            matchCreator,
            _matchmakingNotifier,
            _matchmakingPool);
        var settingsValidator = new RoomSettingsValidator(_matchRepository);
        _privateRoomService = new PrivateRoomService(
            _sessionVerifier, playerVerifier, settingsValidator, roomKeeper, _playingDevice);
    }

    [Fact]
    public void CreateRoom_InvalidSession_ThrowsInvalidSessionException()
    {
        RequestedRoomSettings settings = CreateClassicSettings();

        Action create = () => _privateRoomService.CreateRoom(UnknownToken, settings, _now);

        Assert.Throws<InvalidSessionException>(create);
    }

    [Fact]
    public void CreateRoom_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(HostToken);
        RequestedRoomSettings settings = CreateClassicSettings();

        Action create = () => _privateRoomService.CreateRoom(HostToken, settings, _now);

        Assert.Throws<GuestAccountException>(create);
    }

    [Fact]
    public void CreateRoom_PlayerWithoutNotifications_RejectsNotificationsUnavailable()
    {
        _sessionVerifier.Add(HostToken, _host);
        RequestedRoomSettings settings = CreateClassicSettings();
        Action create = () => _privateRoomService.CreateRoom(HostToken, settings, _now);

        Exception? exception = Record.Exception(create);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.NotificationsUnavailable, rejection?.Rejection);
    }

    [Fact]
    public void CreateRoom_PlayerSearchingMatch_RejectsSearchingMatch()
    {
        AddPlayer(HostToken, _host);
        var matchSearch = new MatchSearch(HostAccountId, HostNickname, ModeStatistic.DefaultEloRating, _classicChoice, _now);
        _matchmakingPool.Place(matchSearch);
        RequestedRoomSettings settings = CreateClassicSettings();
        Action create = () => _privateRoomService.CreateRoom(HostToken, settings, _now);

        Exception? exception = Record.Exception(create);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.SearchingMatch, rejection?.Rejection);
    }

    [Fact]
    public void CreateRoom_PlayerWithUnfinishedMatch_RejectsUnfinishedMatch()
    {
        AddPlayer(HostToken, _host);
        _matchRepository.AccountIdsWithUnfinishedParticipation.Add(HostAccountId);
        RequestedRoomSettings settings = CreateClassicSettings();
        Action create = () => _privateRoomService.CreateRoom(HostToken, settings, _now);

        Exception? exception = Record.Exception(create);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.UnfinishedMatch, rejection?.Rejection);
    }

    [Fact]
    public void CreateRoom_WallsOutOfRange_RejectsInvalidSettings()
    {
        AddPlayer(HostToken, _host);
        var settings = new RequestedRoomSettings(GameModeCode.Classic, TooManyWalls, FiveMinuteClock);
        Action create = () => _privateRoomService.CreateRoom(HostToken, settings, _now);

        Exception? exception = Record.Exception(create);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.InvalidSettings, rejection?.Rejection);
    }

    [Fact]
    public void CreateRoom_InactiveGameMode_RejectsInvalidSettings()
    {
        AddPlayer(HostToken, _host);
        var settings = new RequestedRoomSettings(GameModeCode.Quick, FewWalls, FiveMinuteClock);
        Action create = () => _privateRoomService.CreateRoom(HostToken, settings, _now);

        Exception? exception = Record.Exception(create);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.InvalidSettings, rejection?.Rejection);
    }

    [Fact]
    public void CreateRoom_ValidSettings_SavesOpenRoomWithCode()
    {
        AddHostWithCode();
        RequestedRoomSettings settings = CreateClassicSettings();
        (string Code, RoomStatus Status) expectedRoom = (FirstCode, RoomStatus.Open);

        _privateRoomService.CreateRoom(HostToken, settings, _now);

        Room savedRoom = _roomRepository.AddedRooms.Single();
        Assert.Equal(expectedRoom, (savedRoom.Code, savedRoom.Status));
    }

    [Fact]
    public void CreateRoom_ValidSettings_SeatsHostReadyInFirstSeat()
    {
        AddHostWithCode();
        RequestedRoomSettings settings = CreateClassicSettings();
        var expectedHost = new RoomMemberSnapshot
        {
            AccountId = HostAccountId,
            Nickname = HostNickname,
            SeatIndex = FirstSeatIndex,
            IsReady = true,
            IsHost = true,
            IsAway = false,
            Avatar = ProfileAvatar.Default,
        };

        RoomSnapshot room = _privateRoomService.CreateRoom(HostToken, settings, _now);

        RoomMemberSnapshot host = room.Members.Single();
        Assert.Equal(expectedHost, host);
    }

    [Fact]
    public void CreateRoom_HostAlreadyInRoom_RejectsInRoom()
    {
        OpenHostRoom();
        RequestedRoomSettings settings = CreateClassicSettings();
        Action create = () => _privateRoomService.CreateRoom(HostToken, settings, _now);

        Exception? exception = Record.Exception(create);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.InRoom, rejection?.Rejection);
    }

    [Fact]
    public void CreateRoom_CodeTakenInRepository_UsesNextCode()
    {
        AddHostWithCode();
        _codeGenerator.Codes.Enqueue(SecondCode);
        _roomRepository.TakenCodes.Add(FirstCode);
        RequestedRoomSettings settings = CreateClassicSettings();

        RoomSnapshot room = _privateRoomService.CreateRoom(HostToken, settings, _now);

        Assert.Equal(SecondCode, room.Identity.Code);
    }

    [Fact]
    public void CreateRoom_CodeOfOpenRoom_UsesNextCode()
    {
        OpenHostRoom();
        AddPlayer(ThirdToken, _third);
        _codeGenerator.Codes.Enqueue(FirstCode);
        _codeGenerator.Codes.Enqueue(SecondCode);
        RequestedRoomSettings settings = CreateClassicSettings();

        RoomSnapshot room = _privateRoomService.CreateRoom(ThirdToken, settings, _now);

        Assert.Equal(SecondCode, room.Identity.Code);
    }

    [Fact]
    public void CreateRoom_EveryCodeTaken_ThrowsRoomCodeUnavailableException()
    {
        AddPlayer(HostToken, _host);
        QueueTakenCodesUpToLimit();
        RequestedRoomSettings settings = CreateClassicSettings();

        Action create = () => _privateRoomService.CreateRoom(HostToken, settings, _now);

        Assert.Throws<RoomCodeUnavailableException>(create);
    }

    [Fact]
    public void JoinRoom_UnknownCode_RejectsRoomNotFound()
    {
        OpenHostRoom();
        AddPlayer(GuestToken, _guest);
        Action join = () => _privateRoomService.JoinRoom(GuestToken, WrongCode, _now);

        Exception? exception = Record.Exception(join);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.RoomNotFound, rejection?.Rejection);
    }

    [Fact]
    public void JoinRoom_LowercaseCode_SeatsPlayerNotReady()
    {
        OpenHostRoom();
        AddPlayer(GuestToken, _guest);
        var expectedGuest = new RoomMemberSnapshot
        {
            AccountId = GuestAccountId,
            Nickname = GuestNickname,
            SeatIndex = SecondSeatIndex,
            IsReady = false,
            IsHost = false,
            IsAway = false,
            Avatar = _guestAvatar,
        };

        RoomSnapshot room = _privateRoomService.JoinRoom(GuestToken, LowercaseFirstCode, _now);

        RoomMemberSnapshot guest = room.Members[SecondSeatIndex];
        Assert.Equal(expectedGuest, guest);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public void JoinRoom_EnglishOrSpanishNickname_SeatsSameNickname(string nickname)
    {
        OpenHostRoom();
        var guest = new ConnectedPlayer(GuestAccountId, nickname);
        AddPlayer(GuestToken, guest);

        RoomSnapshot room = _privateRoomService.JoinRoom(GuestToken, FirstCode, _now);

        RoomMemberSnapshot seatedGuest = room.Members[SecondSeatIndex];
        Assert.Equal(nickname, seatedGuest.Nickname);
    }

    [Fact]
    public void JoinRoom_OpenRoom_NotifiesOthersFromJoiningPlayer()
    {
        OpenHostRoom();
        AddPlayer(GuestToken, _guest);

        _privateRoomService.JoinRoom(GuestToken, FirstCode, _now);

        NotifiedRoom update = _roomNotifier.UpdatedRooms.Single();
        Assert.Equal(GuestAccountId, update.OriginAccountId);
    }

    [Fact]
    public void JoinRoom_FullRoom_RejectsRoomFull()
    {
        OpenHostRoomWithGuest();
        AddPlayer(ThirdToken, _third);
        Action join = () => _privateRoomService.JoinRoom(ThirdToken, FirstCode, _now);

        Exception? exception = Record.Exception(join);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.RoomFull, rejection?.Rejection);
    }

    [Fact]
    public void JoinRoom_LimitOfWrongCodesReached_RejectsTooManyAttempts()
    {
        OpenHostRoom();
        AddPlayer(GuestToken, _guest);
        FailCodeAttemptsUpToLimit();
        Action join = () => _privateRoomService.JoinRoom(GuestToken, FirstCode, _now);

        Exception? exception = Record.Exception(join);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.TooManyAttempts, rejection?.Rejection);
    }

    [Fact]
    public void JoinRoom_InMatchCheckFails_ThrowsRoomRepositoryException()
    {
        AddPlayer(GuestToken, _guest);
        _roomRepository.InMatchCheckFailure = new RoomRepositoryException();

        Action join = () => _privateRoomService.JoinRoom(GuestToken, FirstCode, _now);

        Assert.Throws<RoomRepositoryException>(join);
    }

    [Fact]
    public void JoinRoom_RoomAlreadyInMatch_RejectsMatchStarted()
    {
        AddPlayer(GuestToken, _guest);
        _roomRepository.CodesInMatch.Add(FirstCode);
        Action join = () => _privateRoomService.JoinRoom(GuestToken, FirstCode, _now);

        Exception? exception = Record.Exception(join);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.MatchStarted, rejection?.Rejection);
    }

    [Fact]
    public void SetReady_PlayerNotInRoom_RejectsNotInRoom()
    {
        AddPlayer(GuestToken, _guest);
        Action setReady = () => _privateRoomService.SetReady(GuestToken, isReady: true, _now);

        Exception? exception = Record.Exception(setReady);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.NotInRoom, rejection?.Rejection);
    }

    [Fact]
    public void SetReady_Member_FillsTheRoomWithReadyPlayers()
    {
        OpenHostRoomWithGuest();
        bool[] expectedReadyStates = [true, true];

        RoomSnapshot room = _privateRoomService.SetReady(GuestToken, isReady: true, _now);

        IEnumerable<bool> readyStates = room.Members.Select(member => member.IsReady);
        Assert.Equal(expectedReadyStates, readyStates);
    }

    [Fact]
    public void ChangeSettings_Member_RejectsNotHost()
    {
        OpenHostRoomWithGuest();
        RequestedRoomSettings settings = CreateClassicSettings();
        Action change = () => _privateRoomService.ChangeSettings(GuestToken, settings, _now);

        Exception? exception = Record.Exception(change);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.NotHost, rejection?.Rejection);
    }

    [Fact]
    public void ChangeSettings_ReadyMember_ClearsReadyOfMember()
    {
        OpenHostRoomWithGuest();
        _privateRoomService.SetReady(GuestToken, isReady: true, _now);
        RequestedRoomSettings settings = CreateFewWallsSettings();

        RoomSnapshot room = _privateRoomService.ChangeSettings(HostToken, settings, _now);

        RoomMemberSnapshot guest = room.Members[SecondSeatIndex];
        Assert.False(guest.IsReady);
    }

    [Fact]
    public void ChangeSettings_Host_SavesSettingsOfRoom()
    {
        RoomSnapshot openedRoom = OpenHostRoom();
        int roomId = openedRoom.Identity.RoomId;
        RequestedRoomSettings settings = CreateFewWallsSettings();

        _privateRoomService.ChangeSettings(HostToken, settings, _now);

        RoomSettings savedSettings = _roomRepository.ChangedSettingsByRoomId[roomId];
        Assert.Equal(FewWalls, savedSettings.WallsPerPlayer);
    }

    [Fact]
    public void ChangeSettings_FourPlayerRoomToTwoSeatsWithThreeMembers_RejectsTooManyPlayers()
    {
        GameMode fourPlayerMode = GameModeSampleFactory.CreateFourPlayers();
        _matchRepository.ActiveGameMode = fourPlayerMode;
        AddHostWithCode();
        var fourPlayerSettings = new RequestedRoomSettings(GameModeCode.FourPlayers, FewWalls, FiveMinuteClock);
        _privateRoomService.CreateRoom(HostToken, fourPlayerSettings, _now);
        JoinGuest();
        AddPlayer(ThirdToken, _third);
        _privateRoomService.JoinRoom(ThirdToken, FirstCode, _now);
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        _matchRepository.ActiveGameMode = classicMode;
        RequestedRoomSettings classicSettings = CreateClassicSettings();
        Action change = () => _privateRoomService.ChangeSettings(HostToken, classicSettings, _now);

        Exception? exception = Record.Exception(change);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.TooManyPlayers, rejection?.Rejection);
    }

    [Fact]
    public void JoinRoom_Guest_ReturnsANewerVersionOfTheRoom()
    {
        RoomSnapshot openedRoom = OpenHostRoom();
        AddPlayer(GuestToken, _guest);

        RoomSnapshot joinedRoom = _privateRoomService.JoinRoom(GuestToken, FirstCode, _now);

        Assert.True(joinedRoom.Version > openedRoom.Version);
    }

    [Fact]
    public void LeaveRoom_Member_NotifiesRemainingMembers()
    {
        OpenHostRoomWithGuest();
        int[] expectedAccountIds = [HostAccountId];

        _privateRoomService.LeaveRoom(GuestToken, _now);

        NotifiedRoom lastUpdate = _roomNotifier.UpdatedRooms.Last();
        IEnumerable<int> accountIds = lastUpdate.Room.Members.Select(member => member.AccountId);
        Assert.Equal(expectedAccountIds, accountIds);
    }

    [Fact]
    public void LeaveRoom_Host_ClosesRoomInRepository()
    {
        RoomSnapshot openedRoom = OpenHostRoom();
        int[] expectedClosedRoomIds = [openedRoom.Identity.RoomId];

        _privateRoomService.LeaveRoom(HostToken, _now);

        Assert.Equal(expectedClosedRoomIds, _roomRepository.ClosedRoomIds);
    }

    [Fact]
    public void LeaveRoom_HostWithGuest_KeepsRoomOpen()
    {
        OpenHostRoomWithGuest();

        _privateRoomService.LeaveRoom(HostToken, _now);

        Assert.Empty(_roomRepository.ClosedRoomIds);
    }

    [Fact]
    public void LeaveRoom_HostWithGuest_NotifiesGuestAsNewHost()
    {
        OpenHostRoomWithGuest();

        _privateRoomService.LeaveRoom(HostToken, _now);

        NotifiedRoom lastUpdate = _roomNotifier.UpdatedRooms.Last();
        Assert.Equal(GuestAccountId, lastUpdate.Room.GetHost().AccountId);
    }

    [Fact]
    public void LeaveRoom_HostWithGuest_KeepsGuestInRoom()
    {
        OpenHostRoomWithGuest();

        _privateRoomService.LeaveRoom(HostToken, _now);

        bool isGuestInRoom = _roomRegistry.IsInRoom(GuestAccountId);
        Assert.True(isGuestInRoom);
    }

    [Fact]
    public void LeaveRoom_HostWithGuest_FreesHost()
    {
        OpenHostRoomWithGuest();

        _privateRoomService.LeaveRoom(HostToken, _now);

        bool isHostInRoom = _roomRegistry.IsInRoom(HostAccountId);
        Assert.False(isHostInRoom);
    }

    [Fact]
    public void ChangeSettings_GuestAfterHostLeft_SavesSettingsOfRoom()
    {
        OpenHostRoomWithGuest();
        _privateRoomService.LeaveRoom(HostToken, _now);
        RequestedRoomSettings settings = CreateFewWallsSettings();

        RoomSnapshot room = _privateRoomService.ChangeSettings(GuestToken, settings, _now);

        Assert.Equal(FewWalls, room.Settings.WallsPerPlayer);
    }

    [Fact]
    public void LeaveRoom_GuestAfterHostLeft_ClosesRoomInRepository()
    {
        RoomSnapshot openedRoom = OpenHostRoom();
        JoinGuest();
        _privateRoomService.LeaveRoom(HostToken, _now);
        int[] expectedClosedRoomIds = [openedRoom.Identity.RoomId];

        _privateRoomService.LeaveRoom(GuestToken, _now);

        Assert.Equal(expectedClosedRoomIds, _roomRepository.ClosedRoomIds);
    }

    [Fact]
    public void KickPlayer_Guest_FreesTheGuestSeat()
    {
        OpenHostRoomWithGuest();

        RoomSnapshot room = _privateRoomService.KickPlayer(HostToken, GuestNickname, _now);

        Assert.Single(room.Members);
    }

    [Fact]
    public void KickPlayer_Guest_TellsTheGuest()
    {
        OpenHostRoomWithGuest();
        int[] expectedAccountIds = [GuestAccountId];

        _privateRoomService.KickPlayer(HostToken, GuestNickname, _now);

        Assert.Equal(expectedAccountIds, _roomNotifier.KickedAccountIds);
    }

    [Fact]
    public void KickPlayer_Guest_TellsTheOthersFromTheHost()
    {
        OpenHostRoomWithGuest();

        _privateRoomService.KickPlayer(HostToken, GuestNickname, _now);

        NotifiedRoom lastUpdate = _roomNotifier.UpdatedRooms.Last();
        Assert.Equal(HostAccountId, lastUpdate.OriginAccountId);
    }

    [Fact]
    public void KickPlayer_Guest_LetsTheGuestEnterOtherRooms()
    {
        OpenHostRoomWithGuest();

        _privateRoomService.KickPlayer(HostToken, GuestNickname, _now);

        bool isGuestInRoom = _roomRegistry.IsInRoom(GuestAccountId);
        Assert.False(isGuestInRoom);
    }

    [Fact]
    public void JoinRoom_KickedGuest_RejectsKicked()
    {
        OpenHostRoomWithGuest();
        _privateRoomService.KickPlayer(HostToken, GuestNickname, _now);
        Action joinAgain = () => _privateRoomService.JoinRoom(GuestToken, FirstCode, _now);

        Exception? exception = Record.Exception(joinAgain);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.Kicked, rejection?.Rejection);
    }

    [Fact]
    public void KickPlayer_Member_RejectsNotHost()
    {
        OpenHostRoomWithGuest();
        Action kick = () => _privateRoomService.KickPlayer(GuestToken, HostNickname, _now);

        Exception? exception = Record.Exception(kick);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.NotHost, rejection?.Rejection);
    }

    [Fact]
    public void KickPlayer_OwnNickname_RejectsHostNotKickable()
    {
        OpenHostRoomWithGuest();
        Action kick = () => _privateRoomService.KickPlayer(HostToken, HostNickname, _now);

        Exception? exception = Record.Exception(kick);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.HostNotKickable, rejection?.Rejection);
    }

    [Fact]
    public void KickPlayer_PlayerWhoAlreadyLeft_NotifiesNobody()
    {
        OpenHostRoomWithGuest();
        _privateRoomService.LeaveRoom(GuestToken, _now);

        _privateRoomService.KickPlayer(HostToken, GuestNickname, _now);

        Assert.Empty(_roomNotifier.KickedAccountIds);
    }

    [Fact]
    public void StartMatch_FreeSeat_RejectsNotReadyToStart()
    {
        OpenHostRoom();
        Action start = () => _privateRoomService.StartMatch(HostToken, _now);

        Exception? exception = Record.Exception(start);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.NotReadyToStart, rejection?.Rejection);
    }

    [Fact]
    public void StartMatch_GuestNotReady_RejectsNotReadyToStart()
    {
        OpenHostRoomWithGuest();
        Action start = () => _privateRoomService.StartMatch(HostToken, _now);

        Exception? exception = Record.Exception(start);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.NotReadyToStart, rejection?.Rejection);
    }

    [Fact]
    public void StartMatch_Guest_RejectsNotHost()
    {
        OpenReadyRoom(_guest);
        Action start = () => _privateRoomService.StartMatch(GuestToken, _now);

        Exception? exception = Record.Exception(start);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.NotHost, rejection?.Rejection);
    }

    [Fact]
    public void StartMatch_ReadyRoom_SavesPrivateMatchForRoom()
    {
        int roomId = OpenReadyRoom(_guest);

        _privateRoomService.StartMatch(HostToken, _now);

        Match savedMatch = _roomRepository.SavedMatchesByRoomId[roomId];
        Assert.Equal(MatchType.Private, savedMatch.MatchType);
    }

    [Fact]
    public void StartMatch_ReadyRoom_GivesWallsOfRoomToEveryPlayer()
    {
        int roomId = OpenReadyRoom(_guest);
        byte[] expectedWalls = [FewWalls, FewWalls];

        _privateRoomService.StartMatch(HostToken, _now);

        Match savedMatch = _roomRepository.SavedMatchesByRoomId[roomId];
        IEnumerable<byte> remainingWalls = savedMatch.Participations.Select(participation => participation.RemainingWalls);
        Assert.Equal(expectedWalls, remainingWalls);
    }

    [Fact]
    public void StartMatch_ReadyRoom_ReturnsSavedMatchId()
    {
        OpenReadyRoom(_guest);

        int matchId = _privateRoomService.StartMatch(HostToken, _now);

        Assert.Equal(FakeRoomRepository.FirstMatchId, matchId);
    }

    [Fact]
    public void StartMatch_ShuffledTurnOrder_GivesFirstTurnToGuest()
    {
        OpenReadyRoom(_guest);
        _turnOrderShuffler.ShouldReverseOrder = true;
        (int AccountId, byte TurnOrder) expectedFirstPlayer = (GuestAccountId, Match.FirstTurnOrder);

        _privateRoomService.StartMatch(HostToken, _now);

        CreatedMatch createdMatch = _matchmakingNotifier.CreatedMatches.Single();
        CreatedMatchParticipant firstPlayer = createdMatch.Participants[0];
        Assert.Equal(expectedFirstPlayer, (firstPlayer.Player.AccountId, firstPlayer.TurnOrder));
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public void StartMatch_EnglishOrSpanishNickname_KeepsSameNickname(string nickname)
    {
        var guest = new ConnectedPlayer(GuestAccountId, nickname);
        OpenReadyRoom(guest);

        _privateRoomService.StartMatch(HostToken, _now);

        CreatedMatch createdMatch = _matchmakingNotifier.CreatedMatches.Single();
        CreatedMatchParticipant guestParticipant = createdMatch.Participants
            .Single(participant => participant.Player.AccountId == GuestAccountId);
        Assert.Equal(nickname, guestParticipant.Player.Nickname);
    }

    [Fact]
    public void StartMatch_UnregisteredPlayer_SendsNoElo()
    {
        var unregisteredPlayer = new ConnectedPlayer(GuestAccountId, UnregisteredNickname);
        OpenReadyRoom(unregisteredPlayer);

        _privateRoomService.StartMatch(HostToken, _now);

        CreatedMatchParticipant participant = FindGuestParticipant();
        Assert.Null(participant.EloRating);
    }

    [Fact]
    public void StartMatch_RegisteredPlayerWithoutStatistics_SendsTheDefaultElo()
    {
        OpenReadyRoom(_guest);

        _privateRoomService.StartMatch(HostToken, _now);

        CreatedMatchParticipant participant = FindGuestParticipant();
        Assert.Equal(ModeStatistic.DefaultEloRating, participant.EloRating);
    }

    [Fact]
    public void StartMatch_RegisteredPlayerWithStatistics_SendsTheirElo()
    {
        _matchRepository.EloRatingsByAccountId[GuestAccountId] = GuestEloRating;
        OpenReadyRoom(_guest);

        _privateRoomService.StartMatch(HostToken, _now);

        CreatedMatchParticipant participant = FindGuestParticipant();
        Assert.Equal(GuestEloRating, participant.EloRating);
    }

    [Fact]
    public void StartMatch_ReadyRoom_NotifiesMatchWithRoomWalls()
    {
        OpenReadyRoom(_guest);

        _privateRoomService.StartMatch(HostToken, _now);

        CreatedMatch createdMatch = _matchmakingNotifier.CreatedMatches.Single();
        Assert.Equal(FewWalls, createdMatch.Format.WallsPerPlayer);
    }

    [Fact]
    public void StartMatch_ReadyRoom_FreesGuestFromRoom()
    {
        OpenReadyRoom(_guest);

        _privateRoomService.StartMatch(HostToken, _now);

        bool isGuestInRoom = _roomRegistry.IsInRoom(GuestAccountId);
        Assert.False(isGuestInRoom);
    }

    [Fact]
    public void StartMatch_MatchCannotBeSaved_KeepsRoomOpen()
    {
        OpenReadyRoom(_guest);
        _roomRepository.MatchSaveFailure = new RoomRepositoryException();
        Action start = () => _privateRoomService.StartMatch(HostToken, _now);

        _ = Record.Exception(start);

        bool isGuestInRoom = _roomRegistry.IsInRoom(GuestAccountId);
        Assert.True(isGuestInRoom);
    }

    [Fact]
    public void FindOwnRoom_PlayerNotInRoom_ReturnsMissingRoom()
    {
        AddPlayer(GuestToken, _guest);

        Lookup<RoomSnapshot> foundRoom = _privateRoomService.FindOwnRoom(GuestToken, _now);

        Assert.False(foundRoom.IsFound);
    }

    [Fact]
    public void CreateRoom_ConnectedHost_PlaysFromThatDevice()
    {
        AddHostWithCode();

        _privateRoomService.CreateRoom(HostToken, CreateClassicSettings(), _now);

        var expectedSession = new PlayerSession(FakeSessionVerifier.OnlySessionId, HostAccountId);
        Assert.Equal([expectedSession], _playingDevice.TakenBySessions);
    }

    [Fact]
    public void CreateRoom_PlayerAlreadyInRoom_KeepsThePlayingDevice()
    {
        AddHostWithCode();
        _privateRoomService.CreateRoom(HostToken, CreateClassicSettings(), _now);
        _playingDevice.TakenBySessions.Clear();
        Action create = () => _privateRoomService.CreateRoom(HostToken, CreateClassicSettings(), _now);

        Record.Exception(create);

        Assert.Empty(_playingDevice.TakenBySessions);
    }

    [Fact]
    public void JoinRoom_OpenRoom_PlaysFromThatDevice()
    {
        AddHostWithCode();
        AddPlayer(GuestToken, _guest);
        _privateRoomService.CreateRoom(HostToken, CreateClassicSettings(), _now);

        _privateRoomService.JoinRoom(GuestToken, FirstCode, _now);

        var expectedSession = new PlayerSession(FakeSessionVerifier.OnlySessionId, GuestAccountId);
        Assert.Equal(expectedSession, _playingDevice.TakenBySessions[^1]);
    }

    [Fact]
    public void FindOwnRoom_PlayerInRoom_PlaysFromThatDevice()
    {
        AddHostWithCode();
        _privateRoomService.CreateRoom(HostToken, CreateClassicSettings(), _now);
        _playingDevice.TakenBySessions.Clear();

        _privateRoomService.FindOwnRoom(HostToken, _now);

        var expectedSession = new PlayerSession(FakeSessionVerifier.OnlySessionId, HostAccountId);
        Assert.Equal([expectedSession], _playingDevice.TakenBySessions);
    }

    [Fact]
    public void FindOwnRoom_PlayerNotInRoom_KeepsThePlayingDevice()
    {
        AddPlayer(GuestToken, _guest);

        _privateRoomService.FindOwnRoom(GuestToken, _now);

        Assert.Empty(_playingDevice.TakenBySessions);
    }

    private void QueueTakenCodesUpToLimit()
    {
        _roomRepository.TakenCodes.Add(FirstCode);
        for (int drawIndex = 0; drawIndex < RoomKeeper.MaximumCodeDraws; drawIndex++)
        {
            _codeGenerator.Codes.Enqueue(FirstCode);
        }
    }

    private void OpenHostRoomWithGuest()
    {
        OpenHostRoom();
        JoinGuest();
    }

    private RoomSnapshot OpenHostRoom()
    {
        AddHostWithCode();
        RequestedRoomSettings settings = CreateClassicSettings();
        return _privateRoomService.CreateRoom(HostToken, settings, _now);
    }

    private int OpenReadyRoom(ConnectedPlayer guest)
    {
        AddHostWithCode();
        RequestedRoomSettings settings = CreateFewWallsSettings();
        RoomSnapshot room = _privateRoomService.CreateRoom(HostToken, settings, _now);
        AddPlayer(GuestToken, guest);
        _privateRoomService.JoinRoom(GuestToken, FirstCode, _now);
        _privateRoomService.SetReady(GuestToken, isReady: true, _now);
        return room.Identity.RoomId;
    }

    private CreatedMatchParticipant FindGuestParticipant()
    {
        CreatedMatch createdMatch = _matchmakingNotifier.CreatedMatches.Single();
        return createdMatch.Participants.Single(participant => participant.Player.AccountId == GuestAccountId);
    }

    private void AddHostWithCode()
    {
        AddPlayer(HostToken, _host);
        _codeGenerator.Codes.Enqueue(FirstCode);
    }

    private void AddPlayer(string sessionToken, ConnectedPlayer player)
    {
        _sessionVerifier.Add(sessionToken, player);
        _matchmakingNotifier.SubscribedAccountIds.Add(player.AccountId);
        _playingDevice.Connect(player.AccountId);
    }

    private static RequestedRoomSettings CreateClassicSettings()
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        return new RequestedRoomSettings(GameModeCode.Classic, classicMode.WallsPerPlayer, FiveMinuteClock);
    }

    private void JoinGuest()
    {
        AddPlayer(GuestToken, _guest);
        _privateRoomService.JoinRoom(GuestToken, FirstCode, _now);
    }

    private void FailCodeAttemptsUpToLimit()
    {
        Action joinWithWrongCode = () => _privateRoomService.JoinRoom(GuestToken, WrongCode, _now);
        for (int attemptIndex = 0; attemptIndex < RoomPolicy.MaximumFailedCodeAttempts; attemptIndex++)
        {
            _ = Record.Exception(joinWithWrongCode);
        }
    }

    private static RequestedRoomSettings CreateFewWallsSettings()
    {
        return new RequestedRoomSettings(GameModeCode.Classic, FewWalls, FiveMinuteClock);
    }
}
