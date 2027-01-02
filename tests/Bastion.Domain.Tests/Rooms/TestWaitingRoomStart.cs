using System;
using Bastion.Domain.Rooms;
using Xunit;

namespace Bastion.Domain.Tests.Rooms;

public sealed class TestWaitingRoomStart
{
    private const int GuestAccountId = 8;
    private const string GuestNickname = "pedro_peon";

    [Fact]
    public void BeginStart_GuestNotReady_ThrowsInvalidOperationException()
    {
        WaitingRoom room = CreateReadyRoom();
        room.SetReady(GuestAccountId, isReady: false);

        Assert.Throws<InvalidOperationException>(room.BeginStart);
    }

    [Fact]
    public void BeginStart_AlreadyStarting_ThrowsInvalidOperationException()
    {
        WaitingRoom room = CreateReadyRoom();
        room.BeginStart();

        Assert.Throws<InvalidOperationException>(room.BeginStart);
    }

    [Fact]
    public void CancelStart_GuestLeftInAnEarlierStart_ReturnsNobody()
    {
        WaitingRoom room = CreateReadyRoom();
        room.BeginStart();
        room.LeaveDuringStart(GuestAccountId);
        room.CancelStart();
        room.BeginStart();

        Assert.Empty(room.CancelStart());
    }

    private static WaitingRoom CreateReadyRoom()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        var guest = new RoomMember(GuestAccountId, GuestNickname);
        room.Admit(guest);
        room.SetReady(GuestAccountId, isReady: true);
        return room;
    }
}
