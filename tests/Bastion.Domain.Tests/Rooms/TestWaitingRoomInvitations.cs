using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Rooms;
using Xunit;

namespace Bastion.Domain.Tests.Rooms;

public sealed class TestWaitingRoomInvitations
{
    private const int FriendAccountId = 8;
    private const string FriendNickname = "pedro_peon";
    private const int OtherFriendAccountId = 9;
    private const string OtherFriendNickname = "luis_quo";
    private const string HostNickname = "marta_muros";
    private const int SecondSeatIndex = 1;
    private const int HalfLifetimeSeconds = 30;

    private static readonly DateTime _sentAt = new(2026, 11, 5, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _afterLifetime = _sentAt + RoomPolicy.InvitationLifetime;
    private static readonly DateTime _beforeLifetime = _sentAt.AddSeconds(HalfLifetimeSeconds);

    [Fact]
    public void Invite_TwoPlayerRoom_ReservesLastSeat()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();

        room.Invite(CreateFriendInvitation());

        Assert.True(room.IsFull());
    }

    [Fact]
    public void Invite_ReservedLastSeat_ThrowsInvalidOperationException()
    {
        WaitingRoom room = CreateTwoPlayerRoomWithInvitation();
        RoomInvitation otherInvitation = CreateOtherFriendInvitation();

        Action invite = () => room.Invite(otherInvitation);

        Assert.Throws<InvalidOperationException>(invite);
    }

    [Fact]
    public void Invite_AlreadyInvitedFriend_ThrowsInvalidOperationException()
    {
        WaitingRoom room = RoomSampleFactory.CreateFourPlayerRoom();
        room.Invite(CreateFriendInvitation());
        RoomInvitation repeatedInvitation = CreateFriendInvitation();

        Action invite = () => room.Invite(repeatedInvitation);

        Assert.Throws<InvalidOperationException>(invite);
    }

    [Fact]
    public void Admit_ReservedLastSeat_ThrowsInvalidOperationException()
    {
        WaitingRoom room = CreateTwoPlayerRoomWithInvitation();
        var other = new RoomMember(OtherFriendAccountId, OtherFriendNickname);

        Action admit = () => room.Admit(other);

        Assert.Throws<InvalidOperationException>(admit);
    }

    [Fact]
    public void CanSeatAllMembers_InvitationsBeyondNewPlayerCount_ReturnsFalse()
    {
        WaitingRoom room = RoomSampleFactory.CreateFourPlayerRoom();
        room.Invite(CreateFriendInvitation());
        room.Invite(CreateOtherFriendInvitation());
        RoomSettings twoPlayerSettings = RoomSampleFactory.CreateTwoPlayerSettings();

        bool canSeatAllMembers = room.CanSeatAllMembers(twoPlayerSettings);

        Assert.False(canSeatAllMembers);
    }

    [Fact]
    public void AdmitInvitee_InvitedFriend_TakesReservedSeatNotReady()
    {
        WaitingRoom room = CreateTwoPlayerRoomWithInvitation();
        (int SeatIndex, bool IsReady) expectedSeat = (SecondSeatIndex, false);

        room.AdmitInvitee(FriendAccountId);

        RoomMember friend = room.FindMember(FriendNickname).GetValue();
        Assert.Equal(expectedSeat, (friend.SeatIndex, friend.IsReady));
    }

    [Fact]
    public void AdmitInvitee_KickedBefore_ForgetsTheKick()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        room.Admit(new RoomMember(FriendAccountId, FriendNickname));
        room.Kick(FriendAccountId);
        room.Invite(CreateFriendInvitation());

        room.AdmitInvitee(FriendAccountId);

        Assert.False(room.HasKicked(FriendAccountId));
    }

    [Fact]
    public void AdmitInvitee_FreedSeatInTheMiddle_KeepsTheMembersInSeatOrder()
    {
        WaitingRoom room = RoomSampleFactory.CreateFourPlayerRoom();
        room.Admit(new RoomMember(FriendAccountId, FriendNickname));
        room.Admit(new RoomMember(OtherFriendAccountId, OtherFriendNickname));
        room.Remove(FriendAccountId);
        room.Invite(CreateFriendInvitation());

        room.AdmitInvitee(FriendAccountId);

        string[] expectedNicknames = [HostNickname, FriendNickname, OtherFriendNickname];
        Assert.Equal(expectedNicknames, room.Members.Select(member => member.Nickname));
    }

    [Fact]
    public void AdmitInvitee_InvitedFriend_RemovesInvitation()
    {
        WaitingRoom room = CreateTwoPlayerRoomWithInvitation();

        room.AdmitInvitee(FriendAccountId);

        Assert.Empty(room.Invitations);
    }

    [Fact]
    public void AdmitInvitee_NotInvitedPlayer_ThrowsInvalidOperationException()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();

        Action admit = () => room.AdmitInvitee(FriendAccountId);

        Assert.Throws<InvalidOperationException>(admit);
    }

    [Fact]
    public void WithdrawInvitation_InvitedFriend_FreesSeat()
    {
        WaitingRoom room = CreateTwoPlayerRoomWithInvitation();

        room.WithdrawInvitation(FriendAccountId);

        Assert.False(room.IsFull());
    }

    [Fact]
    public void PassHostToNextMember_PendingInvitation_WithdrawsInvitation()
    {
        WaitingRoom room = RoomSampleFactory.CreateFourPlayerRoom();
        var other = new RoomMember(OtherFriendAccountId, OtherFriendNickname);
        room.Admit(other);
        room.Invite(CreateFriendInvitation());

        room.PassHostToNextMember();

        Assert.Empty(room.Invitations);
    }

    [Fact]
    public void RemoveExpiredInvitations_AfterLifetime_ReturnsExpiredInvitation()
    {
        WaitingRoom room = CreateTwoPlayerRoomWithInvitation();

        IReadOnlyList<RoomInvitation> expiredInvitations = room.RemoveExpiredInvitations(_afterLifetime);

        Assert.Single(expiredInvitations);
    }

    [Fact]
    public void RemoveExpiredInvitations_AfterLifetime_FreesSeat()
    {
        WaitingRoom room = CreateTwoPlayerRoomWithInvitation();

        room.RemoveExpiredInvitations(_afterLifetime);

        Assert.False(room.IsFull());
    }

    [Fact]
    public void RemoveExpiredInvitations_BeforeLifetime_KeepsInvitation()
    {
        WaitingRoom room = CreateTwoPlayerRoomWithInvitation();

        room.RemoveExpiredInvitations(_beforeLifetime);

        Assert.Single(room.Invitations);
    }

    [Fact]
    public void IsHostNamed_HostNickname_ReturnsTrue()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();

        bool isHostNamed = room.IsHostNamed(HostNickname);

        Assert.True(isHostNamed);
    }

    [Fact]
    public void IsHostNamed_GuestNickname_ReturnsFalse()
    {
        WaitingRoom room = CreateTwoPlayerRoomWithInvitation();
        room.AdmitInvitee(FriendAccountId);

        bool isHostNamed = room.IsHostNamed(FriendNickname);

        Assert.False(isHostNamed);
    }

    [Fact]
    public void GetRemainingTime_BeforeLifetime_ReturnsTimeLeft()
    {
        RoomInvitation invitation = CreateFriendInvitation();
        TimeSpan expectedRemainingTime = _afterLifetime - _beforeLifetime;

        TimeSpan remainingTime = invitation.GetRemainingTime(_beforeLifetime);

        Assert.Equal(expectedRemainingTime, remainingTime);
    }

    [Fact]
    public void GetRemainingTime_AfterLifetime_ReturnsZero()
    {
        RoomInvitation invitation = CreateFriendInvitation();
        DateTime longAfterLifetime = _afterLifetime + RoomPolicy.InvitationLifetime;

        TimeSpan remainingTime = invitation.GetRemainingTime(longAfterLifetime);

        Assert.Equal(TimeSpan.Zero, remainingTime);
    }

    private static WaitingRoom CreateTwoPlayerRoomWithInvitation()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        room.Invite(CreateFriendInvitation());
        return room;
    }

    private static RoomInvitation CreateFriendInvitation()
    {
        var friend = new RoomMember(FriendAccountId, FriendNickname);
        return new RoomInvitation(friend, _sentAt);
    }

    private static RoomInvitation CreateOtherFriendInvitation()
    {
        var otherFriend = new RoomMember(OtherFriendAccountId, OtherFriendNickname);
        return new RoomInvitation(otherFriend, _sentAt);
    }
}
