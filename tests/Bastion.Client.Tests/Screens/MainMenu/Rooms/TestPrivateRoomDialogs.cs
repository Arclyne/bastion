using System;
using System.Threading.Tasks;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Screens.MainMenu.Rooms;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Rooms;

public sealed class TestPrivateRoomDialogs : IDisposable
{
    private static readonly PrivateRoom _roomWithGuest = PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: false);
    private static readonly PrivateRoom _roomWithReadyGuest =
        PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: true);

    private readonly PrivateRoomBench _bench = new();

    public void Dispose()
    {
        _bench.Dispose();
    }

    [Fact]
    public async Task AcceptOpenDialog_TypedCode_JoinsTheRoom()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        _bench.Rooms.NextRoom = _roomWithGuest;
        PrivateRoomBench.TypeCode(guest);

        await guest.AcceptOpenDialog();

        Assert.True(guest.IsInRoom);
    }

    [Fact]
    public async Task AcceptOpenDialog_SettingsSheet_OpensTheRoom()
    {
        PrivateRoomViewModel host = _bench.CreateHost();
        _bench.Rooms.NextRoom = PrivateRoomSampleFactory.CreateHostAlone();
        host.OpenCreateSheet();

        await host.AcceptOpenDialog();

        Assert.True(host.IsInRoom);
    }

    [Fact]
    public async Task AcceptOpenDialog_KickDialog_KicksThePlayer()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithGuest);
        _bench.Rooms.NextRoom = PrivateRoomSampleFactory.CreateHostAlone();
        host.AskToKick(PrivateRoomSampleFactory.GuestNickname);

        await host.AcceptOpenDialog();

        Assert.Equal([PrivateRoomSampleFactory.GuestNickname], _bench.Rooms.KickedNicknames);
    }

    [Fact]
    public async Task AcceptOpenDialog_ClosedJoinDialogWithCode_SendsNothing()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        PrivateRoomBench.TypeCode(guest);
        guest.JoinDialog.Cancel();

        await guest.AcceptOpenDialog();

        Assert.Equal(0, _bench.Rooms.JoinCount);
    }

    [Fact]
    public async Task ConfirmSheet_ClosedSheet_SendsNothing()
    {
        PrivateRoomViewModel host = _bench.CreateHost();

        await host.ConfirmSheet();

        Assert.Null(_bench.Rooms.CreatedOptions);
    }

    [Fact]
    public void HasOpenDialog_NothingOpen_IsFalse()
    {
        PrivateRoomViewModel host = _bench.CreateHost();

        bool hasOpenDialog = host.HasOpenDialog;

        Assert.False(hasOpenDialog);
    }

    [Fact]
    public void HasOpenDialog_JoinDialogOpen_IsTrue()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        guest.OpenJoinDialog();

        bool hasOpenDialog = guest.HasOpenDialog;

        Assert.True(hasOpenDialog);
    }

    [Fact]
    public void HasOpenDialog_SheetOpen_IsTrue()
    {
        PrivateRoomViewModel host = _bench.CreateHost();
        host.OpenCreateSheet();

        bool hasOpenDialog = host.HasOpenDialog;

        Assert.True(hasOpenDialog);
    }

    [Fact]
    public async Task HasOpenDialog_KickDialogOpen_IsTrue()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithGuest);
        host.AskToKick(PrivateRoomSampleFactory.GuestNickname);

        bool hasOpenDialog = host.HasOpenDialog;

        Assert.True(hasOpenDialog);
    }

    [Fact]
    public async Task CloseOpenDialog_WhileTheRoomOpens_KeepsTheSheet()
    {
        PrivateRoomViewModel host = _bench.CreateHost();
        host.OpenCreateSheet();
        bool isOpenWhileSending = false;
        _bench.Rooms.Failure = new ServerErrorException();
        _bench.Rooms.RequestArrived = () => isOpenWhileSending = IsSheetOpenAfterClosing(host);

        await host.ConfirmSheet();

        Assert.True(isOpenWhileSending);
    }

    [Fact]
    public async Task CloseOpenDialog_WhileThePlayerJoins_KeepsTheJoinDialog()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        PrivateRoomBench.TypeCode(guest);
        bool isOpenWhileSending = false;
        _bench.Rooms.Failure = new ServerErrorException();
        _bench.Rooms.RequestArrived = () => isOpenWhileSending = IsJoinDialogOpenAfterClosing(guest);

        await guest.JoinWithCode();

        Assert.True(isOpenWhileSending);
    }

    [Fact]
    public async Task CloseOpenDialog_WhileThePlayerIsKicked_KeepsTheKickDialog()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithGuest);
        host.AskToKick(PrivateRoomSampleFactory.GuestNickname);
        bool isOpenWhileSending = false;
        _bench.Rooms.RequestArrived = () => isOpenWhileSending = IsKickDialogOpenAfterClosing(host);

        await host.ConfirmKick();

        Assert.True(isOpenWhileSending);
    }

    [Fact]
    public async Task ConfirmKick_Answered_ClosesTheKickDialog()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithGuest);
        host.AskToKick(PrivateRoomSampleFactory.GuestNickname);

        await host.ConfirmKick();

        Assert.False(host.IsKickDialogOpen);
    }

    [Fact]
    public async Task CloseOpenDialog_AfterTheAnswer_ClosesTheSheet()
    {
        PrivateRoomViewModel host = _bench.CreateHost();
        host.OpenCreateSheet();
        _bench.Rooms.Failure = new ServerErrorException();
        await host.ConfirmSheet();

        host.CloseOpenDialog();

        Assert.False(host.Sheet.IsOpen);
    }

    [Fact]
    public async Task CloseOpenDialog_AfterTheAnswer_ClosesTheJoinDialog()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        PrivateRoomBench.TypeCode(guest);
        _bench.Rooms.Failure = new ServerErrorException();
        await guest.JoinWithCode();

        guest.CloseOpenDialog();

        Assert.False(guest.JoinDialog.IsOpen);
    }

    [Fact]
    public async Task ToggleReady_RightAfterJoining_SendsNothing()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);

        await guest.ToggleReady();

        Assert.Null(_bench.Rooms.SentReady);
    }

    [Fact]
    public async Task ToggleReady_AfterThePause_SaysThePlayerIsReady()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        _bench.Time.Advance(PrivateRoomViewModel.PauseBeforeReadyChange);

        await guest.ToggleReady();

        Assert.True(_bench.Rooms.SentReady);
    }

    [Fact]
    public async Task ToggleReady_DoubleClick_KeepsThePlayerReady()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        _bench.Time.Advance(PrivateRoomViewModel.PauseBeforeReadyChange);
        _bench.Rooms.NextRoom = _roomWithReadyGuest;
        await guest.ToggleReady();

        await guest.ToggleReady();

        Assert.True(_bench.Rooms.SentReady);
    }

    [Fact]
    public async Task ToggleReady_RoomUpdatedMeanwhile_DoesNotRestartThePause()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        _bench.Time.Advance(PrivateRoomViewModel.PauseBeforeReadyChange);
        _bench.Rooms.RaiseRoomUpdated(_roomWithGuest);

        await guest.ToggleReady();

        Assert.True(_bench.Rooms.SentReady);
    }

    private static bool IsSheetOpenAfterClosing(PrivateRoomViewModel host)
    {
        host.CloseOpenDialog();
        return host.Sheet.IsOpen;
    }

    private static bool IsJoinDialogOpenAfterClosing(PrivateRoomViewModel guest)
    {
        guest.CloseOpenDialog();
        return guest.JoinDialog.IsOpen;
    }

    private static bool IsKickDialogOpenAfterClosing(PrivateRoomViewModel host)
    {
        host.CloseOpenDialog();
        return host.IsKickDialogOpen;
    }
}
