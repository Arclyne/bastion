using System;
using Bastion.Domain.Friends;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matchmaking;
using Bastion.Domain.Rooms;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Rooms.Invitations;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using Bastion.Server.Application.Tests.GameModes;
using Xunit;

namespace Bastion.Server.Application.Tests.Rooms;

public sealed class TestFriendInvitationService
{
    private const int HostAccountId = 7;
    private const string HostNickname = "marta_muros";
    private const string HostToken = "marta-token";
    private const string HostFriendCode = "MRT4KQ";
    private const int FriendAccountId = 8;
    private const string FriendNickname = "pedro_peon";
    private const string FriendToken = "pedro-token";
    private const string FriendCode = "PDR7WX";
    private const int OtherFriendAccountId = 9;
    private const string OtherFriendNickname = "luis_quo";
    private const string OtherFriendToken = "luis-token";
    private const string OtherFriendCode = "QST3NB";
    private const string StrangerCode = "ZZZ9YY";
    private const string HyphenatedFriendCode = "pd-r7wx";
    private const string GuestToken = "guest-token";
    private const string UnknownHostNickname = "nadie_aqui";
    private const string RoomCode = "K7MTQ3";
    private const string OtherRoomCode = "P4XW92";
    private const byte FiveMinuteClock = 5;
    private const int HalfLifetimeSeconds = 30;
    private const int SecondMemberPosition = 1;

    private static readonly DateTime _now = new(2026, 11, 5, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _afterLifetime = _now + RoomPolicy.InvitationLifetime;
    private static readonly DateTime _halfLifetime = _now.AddSeconds(HalfLifetimeSeconds);
    private static readonly PlayerIdentity _host = new(HostAccountId, HostNickname, HostFriendCode);
    private static readonly PlayerIdentity _friend = new(FriendAccountId, FriendNickname, FriendCode);

    private static readonly PlayerIdentity _otherFriend = new(
        OtherFriendAccountId,
        OtherFriendNickname,
        OtherFriendCode);

    private static readonly SearchChoice _classicChoice =
        new(GameModeCode.Classic, MatchmakingPolicy.DefaultClockMinutes);

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeSessionVerifier _sessionVerifier = new();
    private readonly FakeMatchmakingNotifier _matchmakingNotifier = new();
    private readonly FakePlayingDevice _playingDevice = new();
    private readonly MatchmakingPool _matchmakingPool = new();
    private readonly FakeMatchRepository _matchRepository = new();
    private readonly FakeRoomCodeGenerator _codeGenerator = new();
    private readonly FakeRoomRepository _roomRepository = new();
    private readonly FakeRoomNotifier _roomNotifier = new();
    private readonly RoomRegistry _roomRegistry;
    private readonly RoomKeeper _roomKeeper;
    private readonly PrivateRoomService _privateRoomService;
    private readonly FriendInvitationService _invitationService;

    public TestFriendInvitationService()
    {
        _roomRegistry = new RoomRegistry(_codeGenerator);
        var playerVerifier = new RoomPlayerVerifier(
            _sessionVerifier,
            _matchRepository,
            _matchmakingNotifier,
            _matchmakingPool,
            _roomRegistry,
            _playingDevice);
        var matchCreator = new PrivateMatchCreator(_matchRepository, _roomRepository, new FakeTurnOrderShuffler());
        _roomKeeper = new RoomKeeper(
            _roomRegistry,
            _roomRepository,
            _roomNotifier,
            matchCreator,
            _matchmakingNotifier,
            _matchmakingPool);
        var settingsValidator = new RoomSettingsValidator(_matchRepository);
        _privateRoomService = new PrivateRoomService(
            _sessionVerifier, playerVerifier, settingsValidator, _roomKeeper, _playingDevice);
        _invitationService = new FriendInvitationService(
            _unitOfWork, _sessionVerifier, playerVerifier, settingsValidator, _roomKeeper, _playingDevice);
        _codeGenerator.Codes.Enqueue(RoomCode);
        _codeGenerator.Codes.Enqueue(OtherRoomCode);
    }

    [Fact]
    public void InviteFriend_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(GuestToken);
        RequestedInvitation invitation = CreateInvitation(FriendCode);

        Action invite = () => _invitationService.InviteFriend(GuestToken, invitation, _now);

        Assert.Throws<GuestAccountException>(invite);
    }

    [Fact]
    public void InviteFriend_UnknownCode_RejectsNotFriends()
    {
        AddOnlinePlayer(HostToken, _host);
        RequestedInvitation invitation = CreateInvitation(StrangerCode);

        RoomInvitationRejection? rejection = RecordInvitationRejection(HostToken, invitation);

        Assert.Equal(RoomInvitationRejection.NotFriends, rejection);
    }

    [Fact]
    public void InviteFriend_CodeOfPlayerWhoIsNotFriend_RejectsNotFriends()
    {
        AddOnlinePlayer(HostToken, _host);
        AddOnlinePlayer(FriendToken, _friend);
        RequestedInvitation invitation = CreateInvitation(FriendCode);

        RoomInvitationRejection? rejection = RecordInvitationRejection(HostToken, invitation);

        Assert.Equal(RoomInvitationRejection.NotFriends, rejection);
    }

    [Fact]
    public void InviteFriend_OfflineFriend_RejectsFriendOffline()
    {
        AddOnlinePlayer(HostToken, _host);
        AddFriend(_friend);
        RequestedInvitation invitation = CreateInvitation(FriendCode);

        RoomInvitationRejection? rejection = RecordInvitationRejection(HostToken, invitation);

        Assert.Equal(RoomInvitationRejection.FriendOffline, rejection);
    }

    [Fact]
    public void InviteFriend_FriendSearchingMatch_RejectsFriendSearchingMatch()
    {
        AddOnlinePlayer(HostToken, _host);
        AddOnlineFriend(FriendToken, _friend);
        var friendSearch = new MatchSearch(
            FriendAccountId,
            FriendNickname,
            ModeStatistic.DefaultEloRating,
            _classicChoice,
            _now);
        _matchmakingPool.Place(friendSearch);
        RequestedInvitation invitation = CreateInvitation(FriendCode);

        RoomInvitationRejection? rejection = RecordInvitationRejection(HostToken, invitation);

        Assert.Equal(RoomInvitationRejection.FriendSearchingMatch, rejection);
    }

    [Fact]
    public void InviteFriend_FriendPlayingMatch_RejectsFriendInMatch()
    {
        AddOnlinePlayer(HostToken, _host);
        AddOnlineFriend(FriendToken, _friend);
        _matchRepository.AccountIdsWithUnfinishedParticipation.Add(FriendAccountId);
        RequestedInvitation invitation = CreateInvitation(FriendCode);

        RoomInvitationRejection? rejection = RecordInvitationRejection(HostToken, invitation);

        Assert.Equal(RoomInvitationRejection.FriendInMatch, rejection);
    }

    [Fact]
    public void InviteFriend_FriendInAnotherRoom_RejectsFriendInRoom()
    {
        AddOnlinePlayer(HostToken, _host);
        AddOnlineFriend(FriendToken, _friend);
        _privateRoomService.CreateRoom(FriendToken, CreateClassicSettings(), _now);
        RequestedInvitation invitation = CreateInvitation(FriendCode);

        RoomInvitationRejection? rejection = RecordInvitationRejection(HostToken, invitation);

        Assert.Equal(RoomInvitationRejection.FriendInRoom, rejection);
    }

    [Fact]
    public void InviteFriend_PlayerWithoutRoom_OpensRoomWithReservedSeat()
    {
        AddOnlinePlayer(HostToken, _host);
        AddOnlineFriend(FriendToken, _friend);
        RequestedInvitation invitation = CreateInvitation(FriendCode);

        RoomSnapshot room = _invitationService.InviteFriend(HostToken, invitation, _now);

        Assert.Single(room.Invitations);
    }

    [Fact]
    public void InviteFriend_RoomWithMember_ShowsTheReservedSeatToTheMember()
    {
        InviteFriendIntoRoomWithMember();

        Assert.Single(_roomNotifier.UpdatedRooms[^1].Room.Invitations);
    }

    [Fact]
    public void CreateRoom_PendingChallenge_EndsTheChallenge()
    {
        InviteFriend();

        _privateRoomService.CreateRoom(FriendToken, CreateClassicSettings(), _now);

        Assert.Empty(FindHostRoom().Invitations);
    }

    [Fact]
    public void InviteFriend_HyphenatedLowercaseCode_InvitesFriend()
    {
        AddOnlinePlayer(HostToken, _host);
        AddOnlineFriend(FriendToken, _friend);
        RequestedInvitation invitation = CreateInvitation(HyphenatedFriendCode);

        RoomSnapshot room = _invitationService.InviteFriend(HostToken, invitation, _now);

        Assert.Equal(FriendAccountId, room.GetInvitation(FriendAccountId).AccountId);
    }

    [Fact]
    public void InviteFriend_OnlineFriend_NotifiesFriend()
    {
        AddOnlinePlayer(HostToken, _host);
        AddOnlineFriend(FriendToken, _friend);
        RequestedInvitation invitation = CreateInvitation(FriendCode);

        _invitationService.InviteFriend(HostToken, invitation, _now);

        Assert.Equal(FriendAccountId, Assert.Single(_roomNotifier.SentInvitations).AccountId);
    }

    [Fact]
    public void InviteFriend_HostOfOpenRoom_KeepsItsCode()
    {
        AddOnlinePlayer(HostToken, _host);
        AddOnlineFriend(FriendToken, _friend);
        _privateRoomService.CreateRoom(HostToken, CreateClassicSettings(), _now);
        RequestedInvitation invitation = CreateInvitation(FriendCode);

        RoomSnapshot room = _invitationService.InviteFriend(HostToken, invitation, _now);

        Assert.Equal(RoomCode, room.Identity.Code);
    }

    [Fact]
    public void InviteFriend_FriendAlreadyInvited_RejectsAlreadyInvited()
    {
        InviteFriend();
        RequestedInvitation invitation = CreateInvitation(FriendCode);

        RoomInvitationRejection? rejection = RecordInvitationRejection(HostToken, invitation);

        Assert.Equal(RoomInvitationRejection.AlreadyInvited, rejection);
    }

    [Fact]
    public void InviteFriend_FriendAlreadyInvited_ReportsTimeLeft()
    {
        InviteFriend();
        RequestedInvitation invitation = CreateInvitation(FriendCode);
        TimeSpan expectedRemainingTime = _afterLifetime - _halfLifetime;
        Action invite = () => _invitationService.InviteFriend(HostToken, invitation, _halfLifetime);

        Exception? exception = Record.Exception(invite);

        var rejection = exception as RoomInvitationRejectedException;
        Assert.Equal(expectedRemainingTime, rejection?.RemainingTime);
    }

    [Fact]
    public void InviteFriend_FriendEnteredAnotherRoomMeanwhile_RejectsFriendInRoom()
    {
        RequestedInvitation invitation = CreateInvitationToFriendWhoOpensARoom();

        RoomInvitationRejection? rejection = RecordInvitationRejection(HostToken, invitation);

        Assert.Equal(RoomInvitationRejection.FriendInRoom, rejection);
    }

    [Fact]
    public void InviteFriend_FriendEnteredAnotherRoomMeanwhile_ClosesTheNewRoom()
    {
        RequestedInvitation invitation = CreateInvitationToFriendWhoOpensARoom();

        RecordInvitationRejection(HostToken, invitation);

        Assert.Equal((false, 1), (_roomRegistry.IsInRoom(HostAccountId), _roomRepository.ClosedRoomIds.Count));
    }

    [Fact]
    public void InviteFriend_AlreadyInvitedFromAnOpenRoom_KeepsTheRoom()
    {
        InviteFriend();
        RequestedInvitation invitation = CreateInvitation(FriendCode);

        RecordInvitationRejection(HostToken, invitation);

        Assert.True(_roomRegistry.IsInRoom(HostAccountId));
    }

    [Fact]
    public void AcceptInvitation_SearchStartedMeanwhile_FreesTheSeat()
    {
        InviteFriend();
        var friendSearch = new MatchSearch(
            FriendAccountId,
            FriendNickname,
            ModeStatistic.DefaultEloRating,
            _classicChoice,
            _now);
        _playingDevice.PlayMoved = () => _matchmakingPool.Place(friendSearch);
        Action accept = () => _invitationService.AcceptInvitation(FriendToken, HostNickname, _halfLifetime);

        Record.Exception(accept);

        Assert.False(_roomRegistry.IsInRoom(FriendAccountId));
    }

    [Fact]
    public void InviteFriend_LastSeatReservedForAnotherFriend_RejectsRoomFull()
    {
        InviteFriend();
        AddOnlineFriend(OtherFriendToken, _otherFriend);
        RequestedInvitation invitation = CreateInvitation(OtherFriendCode);
        Action invite = () => _invitationService.InviteFriend(HostToken, invitation, _now);

        Exception? exception = Record.Exception(invite);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.RoomFull, rejection?.Rejection);
    }

    [Fact]
    public void JoinRoom_LastSeatReservedForFriend_RejectsRoomFull()
    {
        InviteFriend();
        AddOnlineFriend(OtherFriendToken, _otherFriend);
        Action join = () => _privateRoomService.JoinRoom(OtherFriendToken, RoomCode, _now);

        Exception? exception = Record.Exception(join);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.RoomFull, rejection?.Rejection);
    }

    [Fact]
    public void AcceptInvitation_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(GuestToken);
        Action accept = () => _invitationService.AcceptInvitation(GuestToken, HostNickname, _now);

        Assert.Throws<GuestAccountException>(accept);
    }

    [Fact]
    public void AcceptInvitation_PendingInvitation_SeatsFriend()
    {
        InviteFriend();

        RoomSnapshot room = _invitationService.AcceptInvitation(FriendToken, HostNickname, _halfLifetime);

        Assert.Equal(FriendAccountId, room.Members[SecondMemberPosition].AccountId);
    }

    [Fact]
    public void AcceptInvitation_PendingInvitation_KeepsFriendInTheRoom()
    {
        InviteFriend();

        _invitationService.AcceptInvitation(FriendToken, HostNickname, _halfLifetime);

        Assert.Equal(RoomCode, FindRoomOf(FriendAccountId).Identity.Code);
    }

    [Fact]
    public void AcceptInvitation_PendingInvitation_RemovesInvitation()
    {
        InviteFriend();

        RoomSnapshot room = _invitationService.AcceptInvitation(FriendToken, HostNickname, _halfLifetime);

        Assert.Empty(room.Invitations);
    }

    [Fact]
    public void AcceptInvitation_PendingInvitation_NotifiesRoom()
    {
        InviteFriend();

        _invitationService.AcceptInvitation(FriendToken, HostNickname, _halfLifetime);

        Assert.Equal(FriendAccountId, _roomNotifier.UpdatedRooms[^1].OriginAccountId);
    }

    [Fact]
    public void AcceptInvitation_SecondHostAlsoInvited_EndsSecondInvitation()
    {
        InviteFriend();
        InviteFriendFromOtherHost();

        _invitationService.AcceptInvitation(FriendToken, HostNickname, _halfLifetime);

        Assert.Equal(OtherFriendNickname, _roomNotifier.EndedInvitations[^1].Room.GetHost().Nickname);
    }

    [Fact]
    public void AcceptInvitation_PendingInvitation_AnnouncesItWasAccepted()
    {
        InviteFriend();

        _invitationService.AcceptInvitation(FriendToken, HostNickname, _halfLifetime);

        Assert.Equal(RoomInvitationEndReason.Accepted, _roomNotifier.EndedInvitations[0].Reason);
    }

    [Fact]
    public void AcceptInvitation_PendingInvitation_PlaysFromThatDevice()
    {
        InviteFriend();

        _invitationService.AcceptInvitation(FriendToken, HostNickname, _halfLifetime);

        var expectedSession = new PlayerSession(FakeSessionVerifier.OnlySessionId, FriendAccountId);
        Assert.Equal(expectedSession, _playingDevice.TakenBySessions[^1]);
    }

    [Fact]
    public void InviteFriend_OnlineFriend_PlaysFromThatDevice()
    {
        InviteFriend();

        var expectedSession = new PlayerSession(FakeSessionVerifier.OnlySessionId, HostAccountId);
        Assert.Equal([expectedSession], _playingDevice.TakenBySessions);
    }

    [Fact]
    public void InviteFriend_HostOfOpenRoom_PlaysFromTheDeviceOfTheChallenge()
    {
        AddOnlinePlayer(HostToken, _host);
        AddOnlineFriend(FriendToken, _friend);
        _privateRoomService.CreateRoom(HostToken, CreateClassicSettings(), _now);
        _playingDevice.TakenBySessions.Clear();
        PlayerSession session = _sessionVerifier.VerifySession(HostToken, _now);

        _invitationService.InviteFriend(HostToken, CreateInvitation(FriendCode), _now);

        Assert.Equal(session, Assert.Single(_playingDevice.TakenBySessions));
    }

    [Fact]
    public void InviteFriend_AlreadyInvitedFriend_KeepsThePlayingDevice()
    {
        InviteFriend();
        _playingDevice.TakenBySessions.Clear();

        RecordInvitationRejection(HostToken, CreateInvitation(FriendCode));

        Assert.Empty(_playingDevice.TakenBySessions);
    }

    [Fact]
    public void JoinRoom_InvitedFriendJoinsByCode_EndsInvitation()
    {
        InviteFriendFromOtherHost();
        AddOnlinePlayer(HostToken, _host);
        _privateRoomService.CreateRoom(HostToken, CreateClassicSettings(), _now);

        _privateRoomService.JoinRoom(FriendToken, OtherRoomCode, _now);

        Assert.Empty(FindRoomOf(OtherFriendAccountId).Invitations);
    }

    [Fact]
    public void AcceptInvitation_AfterLifetime_RejectsNoLongerValid()
    {
        InviteFriend();
        Action accept = () => _invitationService.AcceptInvitation(FriendToken, HostNickname, _afterLifetime);

        Exception? exception = Record.Exception(accept);

        var rejection = exception as RoomInvitationRejectedException;
        Assert.Equal(RoomInvitationRejection.NoLongerValid, rejection?.Rejection);
    }

    [Fact]
    public void AcceptInvitation_UnknownHost_RejectsNoLongerValid()
    {
        InviteFriend();
        Action accept = () => _invitationService.AcceptInvitation(FriendToken, UnknownHostNickname, _now);

        Exception? exception = Record.Exception(accept);

        var rejection = exception as RoomInvitationRejectedException;
        Assert.Equal(RoomInvitationRejection.NoLongerValid, rejection?.Rejection);
    }

    [Fact]
    public void AcceptInvitation_HostLeftRoom_RejectsNoLongerValid()
    {
        InviteFriend();
        _roomKeeper.Leave(HostAccountId, _now);
        Action accept = () => _invitationService.AcceptInvitation(FriendToken, HostNickname, _now);

        Exception? exception = Record.Exception(accept);

        var rejection = exception as RoomInvitationRejectedException;
        Assert.Equal(RoomInvitationRejection.NoLongerValid, rejection?.Rejection);
    }

    [Fact]
    public void AcceptInvitation_FriendStartedSearching_RejectsSearchingMatch()
    {
        InviteFriend();
        var friendSearch = new MatchSearch(
            FriendAccountId,
            FriendNickname,
            ModeStatistic.DefaultEloRating,
            _classicChoice,
            _now);
        _matchmakingPool.Place(friendSearch);
        Action accept = () => _invitationService.AcceptInvitation(FriendToken, HostNickname, _now);

        Exception? exception = Record.Exception(accept);

        var rejection = exception as RoomRejectedException;
        Assert.Equal(RoomRejection.SearchingMatch, rejection?.Rejection);
    }

    [Fact]
    public void DeclineInvitation_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(GuestToken);
        Action decline = () => _invitationService.DeclineInvitation(GuestToken, HostNickname, _now);

        Assert.Throws<GuestAccountException>(decline);
    }

    [Fact]
    public void DeclineInvitation_PendingInvitation_FreesSeat()
    {
        InviteFriend();

        _invitationService.DeclineInvitation(FriendToken, HostNickname, _now);

        Assert.Empty(FindHostRoom().Invitations);
    }

    [Fact]
    public void DeclineInvitation_PendingInvitation_ShowsTheFreeSeat()
    {
        InviteFriend();

        _invitationService.DeclineInvitation(FriendToken, HostNickname, _now);

        Assert.Empty(_roomNotifier.UpdatedRooms[^1].Room.Invitations);
    }

    [Fact]
    public void DeclineInvitation_PendingInvitation_NotifiesDeclined()
    {
        InviteFriend();

        _invitationService.DeclineInvitation(FriendToken, HostNickname, _now);

        Assert.Equal(RoomInvitationEndReason.Declined, Assert.Single(_roomNotifier.EndedInvitations).Reason);
    }

    [Fact]
    public void DeclineInvitation_EndedInvitation_RejectsNoLongerValid()
    {
        InviteFriend();
        _invitationService.DeclineInvitation(FriendToken, HostNickname, _now);
        Action decline = () => _invitationService.DeclineInvitation(FriendToken, HostNickname, _now);

        Exception? exception = Record.Exception(decline);

        var rejection = exception as RoomInvitationRejectedException;
        Assert.Equal(RoomInvitationRejection.NoLongerValid, rejection?.Rejection);
    }

    [Fact]
    public void ExpireInvitations_AfterLifetime_NotifiesExpired()
    {
        InviteFriend();

        _roomKeeper.ExpireInvitations(_afterLifetime);

        Assert.Equal(RoomInvitationEndReason.Expired, Assert.Single(_roomNotifier.EndedInvitations).Reason);
    }

    [Fact]
    public void ExpireInvitations_AfterLifetime_ShowsTheFreeSeat()
    {
        InviteFriend();

        _roomKeeper.ExpireInvitations(_afterLifetime);

        Assert.Empty(_roomNotifier.UpdatedRooms[^1].Room.Invitations);
    }

    [Fact]
    public void ExpireInvitations_AfterLifetime_FreesSeat()
    {
        InviteFriend();

        _roomKeeper.ExpireInvitations(_afterLifetime);

        Assert.Empty(FindHostRoom().Invitations);
    }

    [Fact]
    public void ExpireInvitations_BeforeLifetime_KeepsInvitation()
    {
        InviteFriend();

        _roomKeeper.ExpireInvitations(_halfLifetime);

        Assert.Single(FindHostRoom().Invitations);
    }

    [Fact]
    public void Leave_HostWithPendingInvitation_NotifiesWithdrawn()
    {
        InviteFriend();

        _roomKeeper.Leave(HostAccountId, _now);

        Assert.Equal(RoomInvitationEndReason.Withdrawn, Assert.Single(_roomNotifier.EndedInvitations).Reason);
    }

    [Fact]
    public void Leave_HostWithMemberAndPendingInvitation_NotifiesWithdrawnFromLeavingHost()
    {
        InviteFriendIntoRoomWithMember();

        _roomKeeper.Leave(HostAccountId, _now);

        EndedInvitation withdrawnInvitation = Assert.Single(_roomNotifier.EndedInvitations);
        Assert.Equal(HostAccountId, withdrawnInvitation.Room.GetHost().AccountId);
    }

    [Fact]
    public void Leave_HostWithMemberAndPendingInvitation_FreesInvitedSeat()
    {
        InviteFriendIntoRoomWithMember();

        _roomKeeper.Leave(HostAccountId, _now);

        Assert.Empty(FindRoomOf(OtherFriendAccountId).Invitations);
    }

    [Fact]
    public void EndInvitationsTo_DisconnectedFriend_FreesSeat()
    {
        InviteFriend();

        _roomKeeper.EndInvitationsTo(FriendAccountId);

        Assert.Empty(FindHostRoom().Invitations);
    }

    private RequestedInvitation CreateInvitationToFriendWhoOpensARoom()
    {
        AddOnlinePlayer(HostToken, _host);
        AddOnlineFriend(FriendToken, _friend);
        _playingDevice.PlayMoved = OpenFriendRoomOnce;
        return CreateInvitation(FriendCode);
    }

    private void OpenFriendRoomOnce()
    {
        _playingDevice.PlayMoved = null;
        _privateRoomService.CreateRoom(FriendToken, CreateClassicSettings(), _now);
    }

    private void InviteFriend()
    {
        AddOnlinePlayer(HostToken, _host);
        AddOnlineFriend(FriendToken, _friend);
        RequestedInvitation invitation = CreateInvitation(FriendCode);
        _invitationService.InviteFriend(HostToken, invitation, _now);
    }

    private void InviteFriendIntoRoomWithMember()
    {
        GameMode fourPlayerMode = GameModeSampleFactory.CreateFourPlayers();
        _matchRepository.ActiveGameMode = fourPlayerMode;
        AddOnlinePlayer(HostToken, _host);
        var fourPlayerSettings = new RequestedRoomSettings(
            GameModeCode.FourPlayers, fourPlayerMode.WallsPerPlayer, FiveMinuteClock);
        _privateRoomService.CreateRoom(HostToken, fourPlayerSettings, _now);
        AddOnlinePlayer(OtherFriendToken, _otherFriend);
        _privateRoomService.JoinRoom(OtherFriendToken, RoomCode, _now);
        AddOnlineFriend(FriendToken, _friend);
        var invitation = new RequestedInvitation(FriendCode, fourPlayerSettings);
        _invitationService.InviteFriend(HostToken, invitation, _now);
    }

    private void InviteFriendFromOtherHost()
    {
        AddOnlinePlayer(FriendToken, _friend);
        AddOnlinePlayer(OtherFriendToken, _otherFriend);
        _unitOfWork.AccountRepository.AddPlayerIdentity(_friend);
        var friendship = new Friendship(OtherFriendAccountId, FriendAccountId, _now);
        _unitOfWork.FriendshipRepository.Add(friendship);
        RequestedInvitation invitation = CreateInvitation(FriendCode);
        _invitationService.InviteFriend(OtherFriendToken, invitation, _now);
    }

    private RoomSnapshot FindHostRoom()
    {
        return FindRoomOf(HostAccountId);
    }

    private RoomSnapshot FindRoomOf(int accountId)
    {
        return _roomRegistry.FindRoomOf(accountId).GetValue();
    }

    private RoomInvitationRejection? RecordInvitationRejection(string sessionToken, RequestedInvitation invitation)
    {
        Action invite = () => _invitationService.InviteFriend(sessionToken, invitation, _now);
        Exception? exception = Record.Exception(invite);
        var rejection = exception as RoomInvitationRejectedException;
        return rejection?.Rejection;
    }

    private void AddOnlineFriend(string sessionToken, PlayerIdentity friend)
    {
        AddOnlinePlayer(sessionToken, friend);
        AddFriend(friend);
    }

    private void AddFriend(PlayerIdentity friend)
    {
        _unitOfWork.AccountRepository.AddPlayerIdentity(friend);
        var friendship = new Friendship(HostAccountId, friend.AccountId, _now);
        _unitOfWork.FriendshipRepository.Add(friendship);
    }

    private void AddOnlinePlayer(string sessionToken, PlayerIdentity player)
    {
        _sessionVerifier.Add(sessionToken, player);
        _matchmakingNotifier.SubscribedAccountIds.Add(player.AccountId);
        _playingDevice.Connect(player.AccountId);
    }

    private static RequestedInvitation CreateInvitation(string friendCode)
    {
        return new RequestedInvitation(friendCode, CreateClassicSettings());
    }

    private static RequestedRoomSettings CreateClassicSettings()
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        return new RequestedRoomSettings(GameModeCode.Classic, classicMode.WallsPerPlayer, FiveMinuteClock);
    }
}
