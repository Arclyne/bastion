using System;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Rooms;
using Xunit;

namespace Bastion.Server.Application.Tests.Rooms;

public sealed class TestPrivateRoomAbsences
{
    private static readonly DateTime _now = PrivateRoomServiceBench.Now;
    private static readonly DateTime _graceEnd = _now + RoomPolicy.ReconnectionGrace;

    private readonly PrivateRoomServiceBench _bench = new();

    [Fact]
    public void MarkDisconnected_Guest_KeepsTheSeat()
    {
        _bench.OpenRoomWithGuest();

        LoseGuest();

        Assert.True(IsGuestInRoom());
    }

    [Fact]
    public void MarkDisconnected_Guest_ShowsTheAbsenceToTheOthers()
    {
        _bench.OpenRoomWithGuest();

        LoseGuest();

        Assert.True(IsGuestAway(_bench.RoomNotifier.UpdatedRooms[^1].Room));
    }

    [Fact]
    public void MarkDisconnected_PlayerOutsideRooms_NotifiesNobody()
    {
        _bench.Keeper.MarkDisconnected(PrivateRoomServiceBench.GuestAccountId, _now);

        Assert.Empty(_bench.RoomNotifier.UpdatedRooms);
    }

    [Fact]
    public void FindOwnRoom_GuestBackInTime_TakesTheSeatAgain()
    {
        _bench.OpenRoomWithGuest();
        LoseGuest();
        ReconnectGuest();

        RoomSnapshot room = FindRoomAsGuest().GetValue();

        Assert.False(IsGuestAway(room));
    }

    [Fact]
    public void FindOwnRoom_GuestBackInTime_TellsTheOthers()
    {
        _bench.OpenRoomWithGuest();
        LoseGuest();
        ReconnectGuest();

        FindRoomAsGuest();

        Assert.False(IsGuestAway(_bench.RoomNotifier.UpdatedRooms[^1].Room));
    }

    [Fact]
    public void FindOwnRoom_GuestStillWithoutChannel_StaysAway()
    {
        _bench.OpenRoomWithGuest();
        LoseGuest();

        RoomSnapshot room = FindRoomAsGuest().GetValue();

        Assert.True(IsGuestAway(room));
    }

    [Fact]
    public void FindOwnRoom_GuestWhoNeverLeft_NotifiesNobody()
    {
        _bench.OpenRoomWithGuest();
        int updateCount = _bench.RoomNotifier.UpdatedRooms.Count;

        FindRoomAsGuest();

        Assert.Equal(updateCount, _bench.RoomNotifier.UpdatedRooms.Count);
    }

    [Fact]
    public void RemoveLostMembers_GraceEnded_FreesTheSeat()
    {
        _bench.OpenRoomWithGuest();
        LoseGuest();

        _bench.Keeper.RemoveLostMembers(_graceEnd);

        Assert.False(IsGuestInRoom());
    }

    [Fact]
    public void RemoveLostMembers_GraceEnded_ShowsTheFreeSeatToTheHost()
    {
        _bench.OpenRoomWithGuest();
        LoseGuest();

        _bench.Keeper.RemoveLostMembers(_graceEnd);

        Assert.Single(_bench.RoomNotifier.UpdatedRooms[^1].Room.Members);
    }

    [Fact]
    public void RemoveLostMembers_GuestBackInTime_KeepsTheSeat()
    {
        _bench.OpenRoomWithGuest();
        LoseGuest();
        ReconnectGuest();
        FindRoomAsGuest();

        _bench.Keeper.RemoveLostMembers(_graceEnd);

        Assert.True(IsGuestInRoom());
    }

    [Fact]
    public void RemoveLostMembers_HostLost_HandsTheRoomOver()
    {
        _bench.OpenRoomWithGuest();
        LoseHost();

        _bench.Keeper.RemoveLostMembers(_graceEnd);

        RoomSnapshot room = _bench.Registry.FindRoomOf(PrivateRoomServiceBench.GuestAccountId).GetValue();
        Assert.Equal(PrivateRoomServiceBench.GuestNickname, room.GetHost().Nickname);
    }

    [Fact]
    public void RemoveLostMembers_EveryoneLost_ClosesTheRoomOnce()
    {
        _bench.OpenRoomWithGuest();
        LoseHost();
        LoseGuest();

        _bench.Keeper.RemoveLostMembers(_graceEnd);

        Assert.Single(_bench.Rooms.ClosedRoomIds);
    }

    [Fact]
    public void RemoveLostMembers_RoomCannotBeClosed_DoesNotThrow()
    {
        _bench.OpenHostRoom();
        LoseHost();
        _bench.Rooms.CloseFailure = new RoomRepositoryException();
        Action removeLostMembers = () => _bench.Keeper.RemoveLostMembers(_graceEnd);

        Exception? failure = Record.Exception(removeLostMembers);

        Assert.Null(failure);
    }

    [Fact]
    public void RemoveLostMembers_MatchStarting_KeepsTheSeats()
    {
        _bench.OpenReadyRoom();
        bool isGuestInRoom = false;
        _bench.Rooms.MatchArrived = _ => isGuestInRoom = IsLostGuestInRoomAfterTheGrace();

        _bench.Service.StartMatch(PrivateRoomServiceBench.HostToken, _now);

        Assert.True(isGuestInRoom);
    }

    [Fact]
    public void LeaveAfterLogout_GuestAway_FreesTheSeat()
    {
        _bench.OpenRoomWithGuest();
        LoseGuest();

        _bench.Keeper.LeaveAfterLogout(PrivateRoomServiceBench.GuestAccountId, _now);

        Assert.False(IsGuestInRoom());
    }

    [Fact]
    public void LeaveAfterLogout_GuestAway_ShowsTheFreeSeatToTheHost()
    {
        _bench.OpenRoomWithGuest();
        LoseGuest();

        _bench.Keeper.LeaveAfterLogout(PrivateRoomServiceBench.GuestAccountId, _now);

        Assert.Single(_bench.RoomNotifier.UpdatedRooms[^1].Room.Members);
    }

    [Fact]
    public void LeaveAfterLogout_AbsenceNotReportedYet_FreesTheSeat()
    {
        _bench.OpenRoomWithGuest();

        _bench.Keeper.LeaveAfterLogout(PrivateRoomServiceBench.GuestAccountId, _now);

        Assert.False(IsGuestInRoom());
    }

    [Fact]
    public void LeaveAfterLogout_RoomCannotBeClosed_DoesNotThrow()
    {
        _bench.OpenHostRoom();
        _bench.Rooms.CloseFailure = new RoomRepositoryException();
        Action leave = () => _bench.Keeper.LeaveAfterLogout(PrivateRoomServiceBench.HostAccountId, _now);

        Exception? failure = Record.Exception(leave);

        Assert.Null(failure);
    }

    [Fact]
    public void LeaveAfterLogout_MatchStarting_KeepsTheSeats()
    {
        _bench.OpenReadyRoom();
        bool isGuestInRoom = false;
        _bench.Rooms.MatchArrived = _ => isGuestInRoom = IsLostGuestInRoomAfterLeaving();

        _bench.Service.StartMatch(PrivateRoomServiceBench.HostToken, _now);

        Assert.True(isGuestInRoom);
    }

    [Fact]
    public void StartMatch_GuestAway_RejectsNotReadyToStart()
    {
        _bench.OpenReadyRoom();
        LoseGuest();
        ReconnectGuest();
        Action start = () => _bench.Service.StartMatch(PrivateRoomServiceBench.HostToken, _now);

        var rejection = Record.Exception(start) as RoomRejectedException;

        Assert.Equal(RoomRejection.NotReadyToStart, rejection?.Rejection);
    }

    private static bool IsGuestAway(RoomSnapshot room)
    {
        RoomMemberSnapshot guest = room.Members.First(
            member => member.AccountId == PrivateRoomServiceBench.GuestAccountId);
        return guest.IsAway;
    }

    private bool IsGuestInRoom()
    {
        return _bench.Registry.IsInRoom(PrivateRoomServiceBench.GuestAccountId);
    }

    private bool IsLostGuestInRoomAfterTheGrace()
    {
        LoseGuest();
        _bench.Keeper.RemoveLostMembers(_graceEnd);
        return IsGuestInRoom();
    }

    private bool IsLostGuestInRoomAfterLeaving()
    {
        LoseGuest();
        _bench.Keeper.LeaveAfterLogout(PrivateRoomServiceBench.GuestAccountId, _now);
        return IsGuestInRoom();
    }

    private void LoseGuest()
    {
        _bench.MatchmakingNotifier.SubscribedAccountIds.Remove(PrivateRoomServiceBench.GuestAccountId);
        _bench.Keeper.MarkDisconnected(PrivateRoomServiceBench.GuestAccountId, _now);
    }

    private void LoseHost()
    {
        _bench.MatchmakingNotifier.SubscribedAccountIds.Remove(PrivateRoomServiceBench.HostAccountId);
        _bench.Keeper.MarkDisconnected(PrivateRoomServiceBench.HostAccountId, _now);
    }

    private void ReconnectGuest()
    {
        _bench.MatchmakingNotifier.SubscribedAccountIds.Add(PrivateRoomServiceBench.GuestAccountId);
    }

    private Lookup<RoomSnapshot> FindRoomAsGuest()
    {
        return _bench.Service.FindOwnRoom(PrivateRoomServiceBench.GuestToken, _now);
    }
}
