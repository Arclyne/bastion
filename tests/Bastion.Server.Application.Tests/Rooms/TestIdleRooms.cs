using System;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Rooms;
using Xunit;

namespace Bastion.Server.Application.Tests.Rooms;

public sealed class TestIdleRooms
{
    private static readonly DateTime _now = PrivateRoomServiceBench.Now;
    private static readonly DateTime _limit = _now + RoomPolicy.IdleLimit;

    private readonly PrivateRoomServiceBench _bench = new();

    [Fact]
    public void CloseIdleRooms_NothingChanged_FreesItsMembers()
    {
        _bench.OpenRoomWithGuest();

        ReviewUntilTheLimit();

        Assert.False(_bench.Registry.IsInRoom(PrivateRoomServiceBench.GuestAccountId));
    }

    [Fact]
    public void CloseIdleRooms_NothingChanged_TellsTheWholeRoom()
    {
        _bench.OpenRoomWithGuest();

        ReviewUntilTheLimit();

        Assert.Equal(2, Assert.Single(_bench.RoomNotifier.IdleRooms).Members.Count);
    }

    [Fact]
    public void CloseIdleRooms_NothingChanged_SavesTheClosing()
    {
        _bench.OpenRoomWithGuest();

        ReviewUntilTheLimit();

        Assert.Single(_bench.Rooms.ClosedRoomIds);
    }

    [Fact]
    public void CloseIdleRooms_GuestJustGotReady_KeepsTheRoom()
    {
        _bench.OpenRoomWithGuest();
        _bench.Keeper.CloseIdleRooms(_now);
        _bench.Service.SetReady(PrivateRoomServiceBench.GuestToken, isReady: true, _limit);

        _bench.Keeper.CloseIdleRooms(_limit);

        Assert.True(_bench.Registry.IsInRoom(PrivateRoomServiceBench.GuestAccountId));
    }

    [Fact]
    public void CloseIdleRooms_RoomCannotBeClosed_DoesNotThrow()
    {
        _bench.OpenRoomWithGuest();
        _bench.Rooms.CloseFailure = new RoomRepositoryException();

        Exception? failure = Record.Exception(ReviewUntilTheLimit);

        Assert.Null(failure);
    }

    [Fact]
    public void CloseIdleRooms_MatchStarting_KeepsTheRoom()
    {
        _bench.OpenReadyRoom();
        bool isGuestInRoom = false;
        _bench.Rooms.MatchArrived = _ => isGuestInRoom = IsGuestInRoomAfterTheLimit();

        _bench.Service.StartMatch(PrivateRoomServiceBench.HostToken, _now);

        Assert.True(isGuestInRoom);
    }

    private bool IsGuestInRoomAfterTheLimit()
    {
        ReviewUntilTheLimit();
        return _bench.Registry.IsInRoom(PrivateRoomServiceBench.GuestAccountId);
    }

    private void ReviewUntilTheLimit()
    {
        _bench.Keeper.CloseIdleRooms(_now);
        _bench.Keeper.CloseIdleRooms(_limit);
    }
}
