using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Screens.MainMenu.Rooms;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Rooms;

public sealed class TestPrivateRoomButtons : IDisposable
{
    private static readonly PrivateRoom _hostAlone = PrivateRoomSampleFactory.CreateHostAlone();
    private static readonly PrivateRoom _readyRoom = PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: true);

    private readonly PrivateRoomBench _bench = new();

    public void Dispose()
    {
        _bench.Dispose();
    }

    [Fact]
    public async Task ReadyButtons_Host_AreHidden()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_readyRoom);

        Assert.Equal((false, false), (host.IsReadyShown, host.IsNotReadyShown));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReadyButtons_Guest_OffersTheOppositeOfTheirMark(bool isGuestReady)
    {
        PrivateRoom room = PrivateRoomSampleFactory.CreateWithGuest(isGuestReady);

        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(room);

        Assert.Equal((!isGuestReady, isGuestReady), (guest.IsReadyShown, guest.IsNotReadyShown));
    }

    [Fact]
    public async Task OpenChangeSheet_Guest_StaysClosed()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_readyRoom);

        guest.OpenChangeSheet();

        Assert.False(guest.Sheet.IsOpen);
    }

    [Fact]
    public async Task StartButtonKey_WhileStarting_SaysItIsStarting()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_readyRoom);
        string shownKey = string.Empty;
        _bench.Rooms.RequestArrived = () => shownKey = host.StartButtonKey;

        await host.StartMatch();

        Assert.Equal(nameof(Strings.RoomStarting), shownKey);
    }

    [Fact]
    public async Task CopyButtonKey_BeforeCopying_OffersToCopy()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_hostAlone);

        Assert.Equal(nameof(Strings.RoomCopyCode), host.CopyButtonKey);
    }

    [Fact]
    public async Task IsFourSeatLayout_TwoPlayerRoom_IsFalse()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_hostAlone);

        Assert.False(host.IsFourSeatLayout);
    }
}
