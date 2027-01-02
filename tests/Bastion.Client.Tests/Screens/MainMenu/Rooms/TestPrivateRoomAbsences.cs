using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Screens.MainMenu.Rooms;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Rooms;

public sealed class TestPrivateRoomAbsences : IDisposable
{
    private const int GuestSeat = 1;

    private readonly PrivateRoomBench _bench = new();

    public void Dispose()
    {
        _bench.Dispose();
    }

    [Fact]
    public async Task RoomUpdated_ReadyGuestAway_ShowsOnlyThatTheyAreReconnecting()
    {
        PrivateRoomViewModel host = await OpenRoomWithGuestAway();

        RoomSeatViewModel seat = host.Seats[GuestSeat];
        Assert.Equal((true, false, false), (seat.IsAway, seat.IsReady, seat.IsNotReady));
    }

    [Fact]
    public async Task RoomUpdated_ReadyGuestAway_KeepsTheStartOff()
    {
        PrivateRoomViewModel host = await OpenRoomWithGuestAway();

        Assert.False(host.CanStart);
    }

    [Fact]
    public async Task RoomUpdated_ReadyGuestAway_WaitsForThem()
    {
        PrivateRoomViewModel host = await OpenRoomWithGuestAway();

        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.RoomWaitingReadyFormat,
            PrivateRoomSampleFactory.GuestNickname);
        Assert.Equal(expectedText, host.FooterText);
    }

    [Fact]
    public async Task RoomUpdated_ReadyGuestBack_AllowsTheStart()
    {
        PrivateRoomViewModel host = await OpenRoomWithGuestAway();
        PrivateRoom room = PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: true);

        _bench.Rooms.RaiseRoomUpdated(room);

        Assert.Equal((true, false), (host.CanStart, host.Seats[GuestSeat].IsAway));
    }

    [Fact]
    public async Task RoomUpdated_AwayGuestLeft_ClearsTheSeat()
    {
        PrivateRoomViewModel host = await OpenRoomWithGuestAway();

        _bench.Rooms.RaiseRoomUpdated(PrivateRoomSampleFactory.CreateHostAlone());

        Assert.False(host.Seats[GuestSeat].IsAway);
    }

    [Fact]
    public async Task RoomUpdated_AwayGuestReplacedByAnInvitee_ClearsTheAbsence()
    {
        PrivateRoomViewModel host = await OpenRoomWithGuestAway();

        _bench.Rooms.RaiseRoomUpdated(PrivateRoomSampleFactory.CreateHostWithInvitee());

        Assert.False(host.Seats[GuestSeat].IsAway);
    }

    [Fact]
    public async Task RoomClosed_Idle_ExplainsWhy()
    {
        PrivateRoomViewModel host = await OpenRoomWithGuestAway();

        _bench.Rooms.RaiseRoomClosed(PrivateRoomSampleFactory.Code, RoomCloseReason.Idle);

        Assert.Equal((false, Strings.RoomIdleNotice), (host.IsInRoom, host.NoticeText));
    }

    private Task<PrivateRoomViewModel> OpenRoomWithGuestAway()
    {
        return _bench.OpenRoomAsHost(PrivateRoomSampleFactory.CreateWithGuestAway());
    }
}
