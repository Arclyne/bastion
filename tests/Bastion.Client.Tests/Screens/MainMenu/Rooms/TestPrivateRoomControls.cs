using System;
using System.Threading.Tasks;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Screens.MainMenu.Rooms;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Rooms;

public sealed class TestPrivateRoomControls : IDisposable
{
    private const int GuestSeatIndex = 1;
    private const int InvitationSeconds = 60;
    private const int RetrySeconds = 30;
    private const string ImpossibleCode = "OOOOOO";
    private const string OtherCode = "ABCDEF";

    private static readonly TimeSpan _invitationTime = TimeSpan.FromSeconds(InvitationSeconds);
    private static readonly PrivateRoom _hostAlone = PrivateRoomSampleFactory.CreateHostAlone();
    private static readonly PrivateRoom _hostWithInvitee = PrivateRoomSampleFactory.CreateHostWithInvitee();
    private static readonly PrivateRoom _roomWithGuest = PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: false);

    private static readonly PlayerTag _friend =
        new(PrivateRoomSampleFactory.GuestNickname, PrivateRoomSampleFactory.GuestFriendCode);

    private readonly PrivateRoomBench _bench = new();
    private Task _secondRequest = Task.CompletedTask;
    private int _requestCount;

    public void Dispose()
    {
        _bench.Dispose();
    }

    [Fact]
    public async Task ToggleReady_Host_SendsNothing()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithGuest);
        _bench.Time.Advance(PrivateRoomViewModel.PauseBeforeReadyChange);

        await host.ToggleReady();

        Assert.Null(_bench.Rooms.SentReady);
    }

    [Fact]
    public async Task ToggleReady_OutsideARoom_SendsNothing()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        _bench.Time.Advance(PrivateRoomViewModel.PauseBeforeReadyChange);

        await guest.ToggleReady();

        Assert.Null(_bench.Rooms.SentReady);
    }

    [Fact]
    public async Task ToggleReady_SecondClickWhileSending_AsksOnce()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        _bench.Time.Advance(PrivateRoomViewModel.PauseBeforeReadyChange);

        await SendTwice(guest.ToggleReady);

        Assert.Equal(1, _requestCount);
    }

    [Fact]
    public async Task JoinWithCode_SecondEnterWhileSending_AsksOnce()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        _bench.Rooms.NextRoom = _roomWithGuest;
        PrivateRoomBench.TypeCode(guest);

        await SendTwice(guest.JoinWithCode);

        Assert.Equal(1, _requestCount);
    }

    [Fact]
    public async Task JoinWithCode_ImpossibleCode_SendsNothing()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        guest.OpenJoinDialog();
        guest.JoinDialog.CodeText = ImpossibleCode;

        await guest.JoinWithCode();

        Assert.Equal(0, _bench.Rooms.JoinCount);
    }

    [Fact]
    public async Task RoomUpdated_GuestBecomesReady_ShowsItOnTheSeat()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithGuest);

        _bench.Rooms.RaiseRoomUpdated(PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: true));

        Assert.True(host.Seats[GuestSeatIndex].IsReady);
    }

    [Fact]
    public async Task ChallengeFriend_Invited_ShowsTheReservedSeat()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_hostAlone);
        _bench.Invitations.NextRoom = _hostWithInvitee;

        await host.ChallengeFriend(_friend);

        Assert.True(host.Seats[GuestSeatIndex].IsInvited);
    }

    [Fact]
    public async Task AskToKick_Guest_KeepsTheDialogClosed()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);

        guest.AskToKick(PrivateRoomSampleFactory.HostNickname);

        Assert.False(guest.IsKickDialogOpen);
    }

    [Fact]
    public async Task ConfirmKick_DialogClosed_SendsNothing()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithGuest);

        await host.ConfirmKick();

        Assert.Empty(_bench.Rooms.KickedNicknames);
    }

    [Fact]
    public async Task CancelKick_DialogOpen_ClosesTheDialog()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithGuest);
        host.AskToKick(PrivateRoomSampleFactory.GuestNickname);

        host.CancelKick();

        Assert.False(host.IsKickDialogOpen);
    }

    [Fact]
    public async Task CancelKick_AfterAnotherKick_ClosesTheDialog()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithGuest);
        host.AskToKick(PrivateRoomSampleFactory.GuestNickname);
        await host.ConfirmKick();
        host.AskToKick(PrivateRoomSampleFactory.GuestNickname);

        host.CancelKick();

        Assert.False(host.IsKickDialogOpen);
    }

    [Fact]
    public async Task Disconnected_KickDialogOpen_ClosesTheDialog()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithGuest);
        host.AskToKick(PrivateRoomSampleFactory.GuestNickname);

        _bench.Rooms.RaiseDisconnected();

        Assert.False(host.IsKickDialogOpen);
    }

    [Fact]
    public async Task RoomClosed_AnotherRoom_KeepsTheRoom()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);

        _bench.Rooms.RaiseRoomClosed(OtherCode, RoomCloseReason.Kicked);

        Assert.True(guest.IsInRoom);
    }

    [Fact]
    public async Task Dispose_RoomEndsLater_KeepsItsState()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        guest.Dispose();

        _bench.Rooms.RaiseRoomClosed(PrivateRoomSampleFactory.Code, RoomCloseReason.Kicked);
        _bench.Rooms.RaiseMatchTakenOver();
        _bench.Rooms.RaiseDisconnected();

        Assert.True(guest.IsInRoom);
    }

    [Fact]
    public async Task Dispose_RoomChangesLater_KeepsItsState()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithGuest);
        host.Dispose();

        _bench.Rooms.RaiseRoomUpdated(_hostAlone);

        Assert.False(host.IsAlone);
    }

    [Fact]
    public async Task Dispose_ChallengeDeclinedLater_ShowsNoNotice()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_hostWithInvitee);
        host.Dispose();

        _bench.Invitations.RaiseInvitationEnded(
            PrivateRoomSampleFactory.HostNickname,
            PrivateRoomSampleFactory.GuestNickname,
            InvitationEndReason.Declined);

        Assert.Empty(host.NoticeText);
    }

    [Fact]
    public void Dispose_TimersRunning_StopsThem()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        _bench.Invitations.RaiseInvitationStarted(
            PrivateRoomSampleFactory.HostNickname,
            PrivateRoomSampleFactory.ClassicOptions,
            _invitationTime);
        guest.JoinDialog.ShowRejection(RoomRejection.TooManyAttempts, TimeSpan.FromSeconds(RetrySeconds));

        guest.Dispose();

        Assert.Equal(0, _bench.Time.CountActiveTimers());
    }

    private async Task SendTwice(Func<Task> requestSender)
    {
        _bench.Rooms.RequestArrived = () => CountAndSendAgainOnce(requestSender);
        await requestSender();
        await _secondRequest;
    }

    private void CountAndSendAgainOnce(Func<Task> requestSender)
    {
        _requestCount++;
        if (_requestCount == 1)
        {
            _secondRequest = requestSender();
        }
    }
}
