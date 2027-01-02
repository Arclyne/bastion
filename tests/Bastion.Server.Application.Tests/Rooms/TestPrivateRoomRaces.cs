using Bastion.Domain.GameModes;
using Bastion.Domain.Matchmaking;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Rooms;
using Xunit;

namespace Bastion.Server.Application.Tests.Rooms;

public sealed class TestPrivateRoomRaces
{
    private static readonly SearchChoice _classicChoice =
        new(GameModeCode.Classic, MatchmakingPolicy.DefaultClockMinutes);

    private readonly PrivateRoomServiceBench _bench = new();

    [Fact]
    public void JoinRoom_SearchStartedMeanwhile_RejectsSearchingMatch()
    {
        OpenRoomForGuest();
        _bench.PlayingDevice.PlayMoved = PlaceGuestInTheQueue;

        RoomRejectedException? rejection = RecordJoin();

        Assert.Equal(RoomRejection.SearchingMatch, rejection?.Rejection);
    }

    [Fact]
    public void JoinRoom_SearchStartedMeanwhile_FreesTheSeat()
    {
        OpenRoomForGuest();
        _bench.PlayingDevice.PlayMoved = PlaceGuestInTheQueue;

        RecordJoin();

        Assert.False(_bench.Registry.IsInRoom(PrivateRoomServiceBench.GuestAccountId));
    }

    [Fact]
    public void JoinRoom_ChannelLostMeanwhile_RejectsNotificationsUnavailable()
    {
        OpenRoomForGuest();
        _bench.PlayingDevice.PlayMoved = DropGuestChannel;

        RoomRejectedException? rejection = RecordJoin();

        Assert.Equal(RoomRejection.NotificationsUnavailable, rejection?.Rejection);
    }

    [Fact]
    public void JoinRoom_ChannelLostMeanwhile_FreesTheSeat()
    {
        OpenRoomForGuest();
        _bench.PlayingDevice.PlayMoved = DropGuestChannel;

        RecordJoin();

        Assert.False(_bench.Registry.IsInRoom(PrivateRoomServiceBench.GuestAccountId));
    }

    [Fact]
    public void CreateRoom_SearchStartedMeanwhile_ClosesTheRoom()
    {
        _bench.PlayingDevice.PlayMoved = () => PlaceInTheQueue(
            PrivateRoomServiceBench.HostAccountId,
            PrivateRoomServiceBench.HostNickname);

        Record.Exception(_bench.OpenHostRoom);

        Assert.Equal(
            (false, 1),
            (_bench.Registry.IsInRoom(PrivateRoomServiceBench.HostAccountId), _bench.Rooms.ClosedRoomIds.Count));
    }

    private void OpenRoomForGuest()
    {
        _bench.OpenHostRoom();
        _bench.AddGuest();
    }

    private void PlaceGuestInTheQueue()
    {
        PlaceInTheQueue(PrivateRoomServiceBench.GuestAccountId, PrivateRoomServiceBench.GuestNickname);
    }

    private void PlaceInTheQueue(int accountId, string nickname)
    {
        var search = new MatchSearch(
            accountId,
            nickname,
            ModeStatistic.DefaultEloRating,
            _classicChoice,
            PrivateRoomServiceBench.Now);
        _bench.Pool.Place(search);
    }

    private void DropGuestChannel()
    {
        _bench.MatchmakingNotifier.SubscribedAccountIds.Remove(PrivateRoomServiceBench.GuestAccountId);
    }

    private RoomRejectedException? RecordJoin()
    {
        return Record.Exception(_bench.JoinGuest) as RoomRejectedException;
    }
}
