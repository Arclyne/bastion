using System;
using System.Linq;
using Bastion.Contracts.Rooms;
using Bastion.Contracts.Sessions;
using Bastion.Domain.GameModes;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Rooms;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using Xunit;
using InviteeSummary = (string? Nickname, int RemainingSeconds);

namespace Bastion.Server.Host.Tests.Rooms;

public sealed class TestRoomInvitationService
{
    private const string SessionToken = "open-session-token";
    private const string FriendCode = "PDR7XZ";
    private const string RoomCode = "K7Q2MX";
    private const string HostNickname = "marta_muros";
    private const string FriendNickname = "pedro_paredes";
    private const int RoomId = 31;
    private const int HostAccountId = 4;
    private const int FriendAccountId = 5;
    private const byte WallsPerPlayer = 8;
    private const byte ClockMinutes = 5;
    private const int SecondsSinceInvitation = 20;
    private const int RemainingSeconds = 40;
    private const double RemainingWaitSeconds = 90.2;
    private const int RoundedRemainingWaitSeconds = 91;
    private const int OneCall = 1;
    private const RoomGameMode UnknownGameMode = (RoomGameMode)99;
    private const RoomInvitationRejection UnknownRejection = (RoomInvitationRejection)99;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly RoomOptions _options = new()
    {
        GameMode = RoomGameMode.Classic,
        WallsPerPlayer = WallsPerPlayer,
        ClockMinutes = ClockMinutes,
    };

    private static readonly FriendChallenge _challenge = new()
    {
        FriendCode = FriendCode,
        Options = _options,
    };

    private readonly FakeFriendInvitationService _friendInvitationService = new();
    private readonly RoomInvitationService _roomInvitationService;

    public TestRoomInvitationService()
    {
        var clock = new FixedTimeProvider(_now);
        _roomInvitationService = new RoomInvitationService(_friendInvitationService, clock);
    }

    public static TheoryData<RoomGameMode, GameModeCode> GameModes => new()
    {
        { RoomGameMode.Classic, GameModeCode.Classic },
        { RoomGameMode.FourPlayers, GameModeCode.FourPlayers },
        { RoomGameMode.Quick, GameModeCode.Quick },
    };

    public static TheoryData<RoomInvitationRejection, RoomInvitationRejectionReason> Rejections => new()
    {
        { RoomInvitationRejection.NotFriends, RoomInvitationRejectionReason.NotFriends },
        { RoomInvitationRejection.FriendOffline, RoomInvitationRejectionReason.FriendOffline },
        { RoomInvitationRejection.FriendInMatch, RoomInvitationRejectionReason.FriendInMatch },
        { RoomInvitationRejection.FriendSearchingMatch, RoomInvitationRejectionReason.FriendSearchingMatch },
        { RoomInvitationRejection.FriendInRoom, RoomInvitationRejectionReason.FriendInRoom },
        { RoomInvitationRejection.AlreadyInvited, RoomInvitationRejectionReason.AlreadyInvited },
        { RoomInvitationRejection.NoLongerValid, RoomInvitationRejectionReason.NoLongerValid },
    };

    [Theory]
    [MemberData(nameof(GameModes))]
    public void InviteFriend_GameMode_AsksForItsGameModeCode(RoomGameMode gameMode, GameModeCode expectedCode)
    {
        var options = new RoomOptions { GameMode = gameMode, WallsPerPlayer = WallsPerPlayer, ClockMinutes = ClockMinutes };
        var challenge = new FriendChallenge { FriendCode = FriendCode, Options = options };

        _roomInvitationService.InviteFriend(SessionToken, challenge);

        Assert.Equal(expectedCode, _friendInvitationService.ReceivedInvitation.RequestedSettings.GameMode);
    }

    [Fact]
    public void InviteFriend_Challenge_InvitesWithSameTokenInvitationAndClockTime()
    {
        var expectedSettings = new RequestedRoomSettings(GameModeCode.Classic, WallsPerPlayer, ClockMinutes);
        var expectedInvitation = new RequestedInvitation(FriendCode, expectedSettings);

        _roomInvitationService.InviteFriend(SessionToken, _challenge);

        Assert.Equal((SessionToken, expectedInvitation, _now, OneCall), SummarizeInviteRequest());
    }

    [Fact]
    public void InviteFriend_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action inviteFriend = () => _roomInvitationService.InviteFriend(null, _challenge);

        Assert.Throws<FaultException<InvalidSessionFault>>(inviteFriend);
    }

    [Fact]
    public void InviteFriend_NullChallenge_ThrowsInvalidOptionsRejection()
    {
        Action inviteFriend = () => _roomInvitationService.InviteFriend(SessionToken, null);

        Assert.Equal(RoomRejectionReason.InvalidOptions, RecordRoomRejectionReason(inviteFriend));
    }

    [Fact]
    public void InviteFriend_NullFriendCode_ThrowsInvalidOptionsRejection()
    {
        var challenge = new FriendChallenge { Options = _options };

        Action inviteFriend = () => _roomInvitationService.InviteFriend(SessionToken, challenge);

        Assert.Equal(RoomRejectionReason.InvalidOptions, RecordRoomRejectionReason(inviteFriend));
    }

    [Fact]
    public void InviteFriend_NullOptions_ThrowsInvalidOptionsRejection()
    {
        var challenge = new FriendChallenge { FriendCode = FriendCode };

        Action inviteFriend = () => _roomInvitationService.InviteFriend(SessionToken, challenge);

        Assert.Equal(RoomRejectionReason.InvalidOptions, RecordRoomRejectionReason(inviteFriend));
    }

    [Fact]
    public void InviteFriend_UnknownGameMode_ThrowsInvalidOptionsRejection()
    {
        var options = new RoomOptions { GameMode = UnknownGameMode, WallsPerPlayer = WallsPerPlayer, ClockMinutes = ClockMinutes };
        var challenge = new FriendChallenge { FriendCode = FriendCode, Options = options };

        Action inviteFriend = () => _roomInvitationService.InviteFriend(SessionToken, challenge);

        Assert.Equal(RoomRejectionReason.InvalidOptions, RecordRoomRejectionReason(inviteFriend));
    }

    [Fact]
    public void InviteFriend_InvalidSession_ThrowsInvalidSessionFault()
    {
        _friendInvitationService.Failure = new InvalidSessionException();

        Action inviteFriend = () => _roomInvitationService.InviteFriend(SessionToken, _challenge);

        Assert.Throws<FaultException<InvalidSessionFault>>(inviteFriend);
    }

    [Fact]
    public void InviteFriend_GuestAccount_ThrowsGuestAccountRejection()
    {
        _friendInvitationService.Failure = new GuestAccountException();

        Action inviteFriend = () => _roomInvitationService.InviteFriend(SessionToken, _challenge);

        Assert.Equal(RoomInvitationRejectionReason.GuestAccount, RecordInvitationRejectionReason(inviteFriend));
    }

    [Theory]
    [MemberData(nameof(Rejections))]
    public void InviteFriend_Rejected_ThrowsSameReason(
        RoomInvitationRejection rejection,
        RoomInvitationRejectionReason expectedReason)
    {
        _friendInvitationService.Failure = new RoomInvitationRejectedException(rejection);

        Action inviteFriend = () => _roomInvitationService.InviteFriend(SessionToken, _challenge);

        Assert.Equal(expectedReason, RecordInvitationRejectionReason(inviteFriend));
    }

    [Fact]
    public void InviteFriend_RejectedWithWait_ThrowsRemainingSecondsRoundedUp()
    {
        var remainingTime = TimeSpan.FromSeconds(RemainingWaitSeconds);
        _friendInvitationService.Failure = new RoomInvitationRejectedException(RoomInvitationRejection.AlreadyInvited, remainingTime);
        Action inviteFriend = () => _roomInvitationService.InviteFriend(SessionToken, _challenge);

        Exception? exception = Record.Exception(inviteFriend);

        var rejection = exception as FaultException<RoomInvitationRejectedFault>;
        Assert.Equal(RoundedRemainingWaitSeconds, rejection?.Detail.RemainingSeconds);
    }

    [Fact]
    public void InviteFriend_UnknownRejection_ThrowsArgumentOutOfRangeException()
    {
        _friendInvitationService.Failure = new RoomInvitationRejectedException(UnknownRejection);

        Action inviteFriend = () => _roomInvitationService.InviteFriend(SessionToken, _challenge);

        Assert.Throws<ArgumentOutOfRangeException>(inviteFriend);
    }

    [Fact]
    public void InviteFriend_RoomRejected_ThrowsSameRoomReason()
    {
        _friendInvitationService.Failure = new RoomRejectedException(RoomRejection.InRoom);

        Action inviteFriend = () => _roomInvitationService.InviteFriend(SessionToken, _challenge);

        Assert.Equal(RoomRejectionReason.InRoom, RecordRoomRejectionReason(inviteFriend));
    }

    [Fact]
    public void InviteFriend_RoomCodeUnavailable_ThrowsUntypedFault()
    {
        _friendInvitationService.Failure = new RoomCodeUnavailableException();

        Action inviteFriend = () => _roomInvitationService.InviteFriend(SessionToken, _challenge);

        Assert.Throws<FaultException>(inviteFriend);
    }

    [Fact]
    public void InviteFriend_RoomRepositoryFailure_ThrowsUntypedFault()
    {
        _friendInvitationService.Failure = new RoomRepositoryException();

        Action inviteFriend = () => _roomInvitationService.InviteFriend(SessionToken, _challenge);

        Assert.Throws<FaultException>(inviteFriend);
    }

    [Fact]
    public void InviteFriend_MatchRepositoryFailure_ThrowsUntypedFault()
    {
        _friendInvitationService.Failure = new MatchRepositoryException();

        Action inviteFriend = () => _roomInvitationService.InviteFriend(SessionToken, _challenge);

        Assert.Throws<FaultException>(inviteFriend);
    }

    [Fact]
    public void InviteFriend_DatabaseFailure_ThrowsUntypedFault()
    {
        _friendInvitationService.Failure = new FakeDbException();

        Action inviteFriend = () => _roomInvitationService.InviteFriend(SessionToken, _challenge);

        Assert.Throws<FaultException>(inviteFriend);
    }

    [Fact]
    public void InviteFriend_DatabaseFailure_KeepsDatabaseMessageOut()
    {
        _friendInvitationService.Failure = new FakeDbException();
        Action inviteFriend = () => _roomInvitationService.InviteFriend(SessionToken, _challenge);

        Exception? exception = Record.Exception(inviteFriend);

        Assert.DoesNotContain(FakeDbException.UnreachableDatabaseMessage, exception?.Message);
    }

    [Fact]
    public void InviteFriend_InvitedRoom_ReturnsSameCodeAndInvitee()
    {
        _friendInvitationService.RoomAnswer = CreateRoomWithInvitedFriend();

        RoomState room = _roomInvitationService.InviteFriend(SessionToken, _challenge);

        Assert.Equal((RoomCode, (FriendNickname, RemainingSeconds)), (room.Code, SummarizeOnlyInvitee(room)));
    }

    [Fact]
    public void AcceptInvitation_HostNickname_AcceptsWithSameTokenNicknameAndClockTime()
    {
        _roomInvitationService.AcceptInvitation(SessionToken, HostNickname);

        Assert.Equal((SessionToken, HostNickname, _now, OneCall), SummarizeAnswerRequest(_friendInvitationService.AcceptCallCount));
    }

    [Fact]
    public void AcceptInvitation_NullHostNickname_AcceptsWithEmptyNickname()
    {
        _roomInvitationService.AcceptInvitation(SessionToken, null);

        Assert.Equal(string.Empty, _friendInvitationService.ReceivedHostNickname);
    }

    [Fact]
    public void AcceptInvitation_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action acceptInvitation = () => _roomInvitationService.AcceptInvitation(null, HostNickname);

        Assert.Throws<FaultException<InvalidSessionFault>>(acceptInvitation);
    }

    [Fact]
    public void AcceptInvitation_InvalidSession_ThrowsInvalidSessionFault()
    {
        _friendInvitationService.Failure = new InvalidSessionException();

        Action acceptInvitation = () => _roomInvitationService.AcceptInvitation(SessionToken, HostNickname);

        Assert.Throws<FaultException<InvalidSessionFault>>(acceptInvitation);
    }

    [Fact]
    public void AcceptInvitation_GuestAccount_ThrowsGuestAccountRejection()
    {
        _friendInvitationService.Failure = new GuestAccountException();

        Action acceptInvitation = () => _roomInvitationService.AcceptInvitation(SessionToken, HostNickname);

        Assert.Equal(RoomInvitationRejectionReason.GuestAccount, RecordInvitationRejectionReason(acceptInvitation));
    }

    [Fact]
    public void AcceptInvitation_NoLongerValid_ThrowsNoLongerValidRejection()
    {
        _friendInvitationService.Failure = new RoomInvitationRejectedException(RoomInvitationRejection.NoLongerValid);

        Action acceptInvitation = () => _roomInvitationService.AcceptInvitation(SessionToken, HostNickname);

        Assert.Equal(RoomInvitationRejectionReason.NoLongerValid, RecordInvitationRejectionReason(acceptInvitation));
    }

    [Fact]
    public void AcceptInvitation_RoomFull_ThrowsRoomFullRejection()
    {
        _friendInvitationService.Failure = new RoomRejectedException(RoomRejection.RoomFull);

        Action acceptInvitation = () => _roomInvitationService.AcceptInvitation(SessionToken, HostNickname);

        Assert.Equal(RoomRejectionReason.RoomFull, RecordRoomRejectionReason(acceptInvitation));
    }

    [Fact]
    public void AcceptInvitation_JoinedRoom_ReturnsSameMembersInSeatOrder()
    {
        _friendInvitationService.RoomAnswer = CreateRoomWithJoinedFriend();
        string?[] expectedNicknames = [HostNickname, FriendNickname];

        RoomState room = _roomInvitationService.AcceptInvitation(SessionToken, HostNickname);

        Assert.Equal(expectedNicknames, ListMemberNicknames(room));
    }

    [Fact]
    public void AcceptInvitation_RoomWithPendingInvitee_ReturnsRemainingSecondsAtClockTime()
    {
        _friendInvitationService.RoomAnswer = CreateRoomWithInvitedFriend();

        RoomState room = _roomInvitationService.AcceptInvitation(SessionToken, HostNickname);

        Assert.Equal((FriendNickname, RemainingSeconds), SummarizeOnlyInvitee(room));
    }

    [Fact]
    public void DeclineInvitation_HostNickname_DeclinesWithSameTokenNicknameAndClockTime()
    {
        _roomInvitationService.DeclineInvitation(SessionToken, HostNickname);

        Assert.Equal((SessionToken, HostNickname, _now, OneCall), SummarizeAnswerRequest(_friendInvitationService.DeclineCallCount));
    }

    [Fact]
    public void DeclineInvitation_NullHostNickname_DeclinesWithEmptyNickname()
    {
        _roomInvitationService.DeclineInvitation(SessionToken, null);

        Assert.Equal(string.Empty, _friendInvitationService.ReceivedHostNickname);
    }

    [Fact]
    public void DeclineInvitation_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action declineInvitation = () => _roomInvitationService.DeclineInvitation(null, HostNickname);

        Assert.Throws<FaultException<InvalidSessionFault>>(declineInvitation);
    }

    [Fact]
    public void DeclineInvitation_InvalidSession_ThrowsInvalidSessionFault()
    {
        _friendInvitationService.Failure = new InvalidSessionException();

        Action declineInvitation = () => _roomInvitationService.DeclineInvitation(SessionToken, HostNickname);

        Assert.Throws<FaultException<InvalidSessionFault>>(declineInvitation);
    }

    [Fact]
    public void DeclineInvitation_GuestAccount_ThrowsGuestAccountRejection()
    {
        _friendInvitationService.Failure = new GuestAccountException();

        Action declineInvitation = () => _roomInvitationService.DeclineInvitation(SessionToken, HostNickname);

        Assert.Equal(RoomInvitationRejectionReason.GuestAccount, RecordInvitationRejectionReason(declineInvitation));
    }

    [Fact]
    public void DeclineInvitation_NoLongerValid_ThrowsNoLongerValidRejection()
    {
        _friendInvitationService.Failure = new RoomInvitationRejectedException(RoomInvitationRejection.NoLongerValid);

        Action declineInvitation = () => _roomInvitationService.DeclineInvitation(SessionToken, HostNickname);

        Assert.Equal(RoomInvitationRejectionReason.NoLongerValid, RecordInvitationRejectionReason(declineInvitation));
    }

    private static WaitingRoom CreateHostedRoom()
    {
        var identity = new RoomIdentity(RoomId, RoomCode);
        var settings = new RoomSettings(FakeGameModes.CreateClassic(), WallsPerPlayer, ClockMinutes);
        var host = new RoomMember(HostAccountId, HostNickname);
        return new WaitingRoom(identity, settings, host);
    }

    private static RoomSnapshot CreateRoomWithInvitedFriend()
    {
        WaitingRoom room = CreateHostedRoom();
        DateTime sentAt = _now.AddSeconds(-SecondsSinceInvitation);
        var invitation = new RoomInvitation(new RoomMember(FriendAccountId, FriendNickname), sentAt);
        room.Invite(invitation);
        return RoomSnapshot.Capture(room);
    }

    private static RoomSnapshot CreateRoomWithJoinedFriend()
    {
        WaitingRoom room = CreateHostedRoom();
        room.Admit(new RoomMember(FriendAccountId, FriendNickname));
        return RoomSnapshot.Capture(room);
    }

    private static RoomRejectionReason? RecordRoomRejectionReason(Action operation)
    {
        Exception? exception = Record.Exception(operation);
        var rejection = exception as FaultException<RoomRejectedFault>;
        return rejection?.Detail.Reason;
    }

    private static RoomInvitationRejectionReason? RecordInvitationRejectionReason(Action operation)
    {
        Exception? exception = Record.Exception(operation);
        var rejection = exception as FaultException<RoomInvitationRejectedFault>;
        return rejection?.Detail.Reason;
    }

    private static InviteeSummary SummarizeOnlyInvitee(RoomState room)
    {
        RoomInviteeState invitee = room.Invitees?.Single() ?? new RoomInviteeState();
        return (invitee.Nickname, invitee.RemainingSeconds);
    }

    private static string?[] ListMemberNicknames(RoomState room)
    {
        RoomMemberState[] members = room.Members ?? [];
        return
        [
            .. members
                .Select(member => member.Nickname),
        ];
    }

    private (string, RequestedInvitation, DateTime, int) SummarizeInviteRequest()
    {
        return (_friendInvitationService.ReceivedSessionToken, _friendInvitationService.ReceivedInvitation, _friendInvitationService.ReceivedNow, _friendInvitationService.InviteCallCount);
    }

    private (string, string, DateTime, int) SummarizeAnswerRequest(int callCount)
    {
        return (_friendInvitationService.ReceivedSessionToken, _friendInvitationService.ReceivedHostNickname, _friendInvitationService.ReceivedNow, callCount);
    }
}
