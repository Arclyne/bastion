using System;
using Bastion.Domain.Rooms;
using Xunit;

namespace Bastion.Domain.Tests.Rooms;

public sealed class TestWaitingRoomAbsences
{
    private const int GuestAccountId = 8;
    private const string GuestNickname = "pedro_peon";
    private const int ThirdAccountId = 9;
    private const string ThirdNickname = "luis_quo";
    private const string UnregisteredNickname = "Guest#4821";
    private const string OtherUnregisteredNickname = "Guest#4822";

    private static readonly DateTime _disconnectedAt = new(2027, 1, 1, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _graceEnd = _disconnectedAt + RoomPolicy.ReconnectionGrace;

    [Fact]
    public void IsReadyToStart_ReadyMemberAway_ReturnsFalse()
    {
        WaitingRoom room = CreateReadyRoom();
        room.MarkDisconnected(GuestAccountId, _disconnectedAt);

        Assert.False(room.IsReadyToStart());
    }

    [Fact]
    public void IsReadyToStart_ReadyMemberBack_ReturnsTrue()
    {
        WaitingRoom room = CreateReadyRoom();
        room.MarkDisconnected(GuestAccountId, _disconnectedAt);
        room.MarkReconnected(GuestAccountId);

        Assert.True(room.IsReadyToStart());
    }

    [Fact]
    public void ListLostMembers_JustBeforeTheGraceEnds_ReturnsNobody()
    {
        WaitingRoom room = CreateReadyRoom();
        room.MarkDisconnected(GuestAccountId, _disconnectedAt);

        Assert.Empty(room.ListLostMembers(_graceEnd.AddTicks(-1)));
    }

    [Fact]
    public void ListLostMembers_GraceEnded_ReturnsOnlyTheAwayMember()
    {
        WaitingRoom room = CreateReadyRoom();
        room.MarkDisconnected(GuestAccountId, _disconnectedAt);

        RoomMember lostMember = Assert.Single(room.ListLostMembers(_graceEnd));

        Assert.Equal(GuestAccountId, lostMember.AccountId);
    }

    [Fact]
    public void ListLostMembers_MemberBack_ReturnsNobody()
    {
        WaitingRoom room = CreateReadyRoom();
        room.MarkDisconnected(GuestAccountId, _disconnectedAt);
        room.MarkReconnected(GuestAccountId);

        Assert.Empty(room.ListLostMembers(_graceEnd));
    }

    [Fact]
    public void PassHostToNextMember_LowestSeatAway_PassesToThePresentPlayer()
    {
        WaitingRoom room = CreateRoomWithThreeMembers(GuestNickname, ThirdNickname);
        room.MarkDisconnected(GuestAccountId, _disconnectedAt);

        room.PassHostToNextMember();

        Assert.Equal(ThirdAccountId, room.HostAccountId);
    }

    [Fact]
    public void PassHostToNextMember_OnlyRegisteredPlayerAway_StillPassesToThem()
    {
        WaitingRoom room = CreateRoomWithThreeMembers(UnregisteredNickname, ThirdNickname);
        room.MarkDisconnected(ThirdAccountId, _disconnectedAt);

        room.PassHostToNextMember();

        Assert.Equal(ThirdAccountId, room.HostAccountId);
    }

    [Fact]
    public void PassHostToNextMember_OnlyGuestsAndTheFirstAway_PassesToThePresentGuest()
    {
        WaitingRoom room = CreateRoomWithThreeMembers(UnregisteredNickname, OtherUnregisteredNickname);
        room.MarkDisconnected(GuestAccountId, _disconnectedAt);

        room.PassHostToNextMember();

        Assert.Equal(ThirdAccountId, room.HostAccountId);
    }

    private static WaitingRoom CreateReadyRoom()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        var guest = new RoomMember(GuestAccountId, GuestNickname);
        room.Admit(guest);
        room.SetReady(GuestAccountId, isReady: true);
        return room;
    }

    private static WaitingRoom CreateRoomWithThreeMembers(string secondNickname, string thirdNickname)
    {
        WaitingRoom room = RoomSampleFactory.CreateFourPlayerRoom();
        var second = new RoomMember(GuestAccountId, secondNickname);
        var third = new RoomMember(ThirdAccountId, thirdNickname);
        room.Admit(second);
        room.Admit(third);
        return room;
    }
}
