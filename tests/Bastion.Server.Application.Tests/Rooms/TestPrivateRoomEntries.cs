using System;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matchmaking;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using Xunit;

namespace Bastion.Server.Application.Tests.Rooms;

public sealed class TestPrivateRoomEntries
{
    private const string OtherCode = "P4XW92";
    private const int FirstRoomId = 1;

    private static readonly SearchChoice _classicChoice =
        new(GameModeCode.Classic, MatchmakingPolicy.DefaultClockMinutes);

    private readonly PrivateRoomServiceBench _bench = new();

    [Fact]
    public void JoinRoom_PlayerWithUnfinishedMatch_RejectsUnfinishedMatch()
    {
        _bench.OpenHostRoom();
        _bench.AddGuest();
        _bench.Matches.AccountIdsWithUnfinishedParticipation.Add(PrivateRoomServiceBench.GuestAccountId);

        RoomRejection? rejection = RecordJoinRejection();

        Assert.Equal(RoomRejection.UnfinishedMatch, rejection);
    }

    [Fact]
    public void JoinRoom_PlayerSearchingMatch_RejectsSearchingMatch()
    {
        _bench.OpenHostRoom();
        _bench.AddGuest();
        var search = new MatchSearch(
            PrivateRoomServiceBench.GuestAccountId,
            PrivateRoomServiceBench.GuestNickname,
            ModeStatistic.DefaultEloRating,
            _classicChoice,
            PrivateRoomServiceBench.Now);
        _bench.Pool.Place(search);

        RoomRejection? rejection = RecordJoinRejection();

        Assert.Equal(RoomRejection.SearchingMatch, rejection);
    }

    [Fact]
    public void JoinRoom_PlayerWithoutNotifications_RejectsNotificationsUnavailable()
    {
        _bench.OpenHostRoom();
        var guest = new ConnectedPlayer(PrivateRoomServiceBench.GuestAccountId, PrivateRoomServiceBench.GuestNickname);
        _bench.Sessions.Add(PrivateRoomServiceBench.GuestToken, guest);

        RoomRejection? rejection = RecordJoinRejection();

        Assert.Equal(RoomRejection.NotificationsUnavailable, rejection);
    }

    [Fact]
    public void CreateRoom_EnteredAnotherRoomMeanwhile_ClosesTheRoomThatWasNotOpened()
    {
        _bench.OfferCode(OtherCode);
        _bench.Rooms.RoomArrived = OpenAnotherRoomOnce;

        Record.Exception(_bench.OpenHostRoom);

        Assert.Equal(FirstRoomId, Assert.Single(_bench.Rooms.ClosedRoomIds));
    }

    [Fact]
    public void SetReady_Guest_TellsTheOthers()
    {
        _bench.OpenRoomWithGuest();

        RoomSnapshot room = _bench.Service.SetReady(
            PrivateRoomServiceBench.GuestToken,
            isReady: true,
            PrivateRoomServiceBench.Now);

        var expectedNotice = new NotifiedRoom(room, PrivateRoomServiceBench.GuestAccountId);
        Assert.Equal(expectedNotice, _bench.RoomNotifier.UpdatedRooms[^1]);
    }

    [Fact]
    public void ChangeSettings_Host_TellsTheOthers()
    {
        _bench.OpenRoomWithGuest();

        RoomSnapshot room = _bench.Service.ChangeSettings(
            PrivateRoomServiceBench.HostToken,
            PrivateRoomServiceBench.CreateClassicSettings(),
            PrivateRoomServiceBench.Now);

        var expectedNotice = new NotifiedRoom(room, PrivateRoomServiceBench.HostAccountId);
        Assert.Equal(expectedNotice, _bench.RoomNotifier.UpdatedRooms[^1]);
    }

    private void OpenAnotherRoomOnce()
    {
        _bench.Rooms.RoomArrived = null;
        _bench.Service.CreateRoom(
            PrivateRoomServiceBench.HostToken,
            PrivateRoomServiceBench.CreateClassicSettings(),
            PrivateRoomServiceBench.Now);
    }

    private RoomRejection? RecordJoinRejection()
    {
        Exception? exception = Record.Exception(_bench.JoinGuest);
        var rejection = exception as RoomRejectedException;
        return rejection?.Rejection;
    }
}
