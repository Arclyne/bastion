using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Rooms;
using Bastion.Client.Screens.MainMenu.Rooms.Invitations;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Rooms;

public sealed class TestPrivateRoomNotices : IDisposable
{
    private const string OtherCode = "ABCDEF";
    private const int InvitationSeconds = 60;

    private static readonly TimeSpan _invitationTime = TimeSpan.FromSeconds(InvitationSeconds);
    private static readonly PrivateRoom _hostAlone = PrivateRoomSampleFactory.CreateHostAlone();
    private static readonly PrivateRoom _handedOverRoom = PrivateRoomSampleFactory.CreateHandedOverToGuest();
    private static readonly PrivateRoom _handedOverWithCompany =
        PrivateRoomSampleFactory.CreateHandedOverWithCompany();

    private static readonly PrivateRoom _roomWithGuest = PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: false);
    private static readonly PrivateRoom _roomWithReadyGuest =
        PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: true);

    private static readonly PlayerTag _friend =
        new(PrivateRoomSampleFactory.GuestNickname, PrivateRoomSampleFactory.GuestFriendCode);

    private readonly PrivateRoomBench _bench = new();
    private int _sessionEndCount;

    public void Dispose()
    {
        _bench.Dispose();
    }

    [Fact]
    public async Task ToggleReady_SessionEnded_ReportsTheEndOfTheSession()
    {
        PrivateRoomViewModel guest = await JoinAndWait();
        EndSessionOnNextRequest(guest);

        await guest.ToggleReady();

        Assert.Equal(1, _sessionEndCount);
    }

    [Fact]
    public async Task JoinWithCode_SessionEnded_ReportsTheEndOfTheSession()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        PrivateRoomBench.TypeCode(guest);
        EndSessionOnNextRequest(guest);

        await guest.JoinWithCode();

        Assert.Equal(1, _sessionEndCount);
    }

    [Fact]
    public async Task StartMatch_SessionEnded_ReportsTheEndOfTheSession()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithReadyGuest);
        EndSessionOnNextRequest(host);

        await host.StartMatch();

        Assert.Equal(1, _sessionEndCount);
    }

    [Fact]
    public async Task RestoreOwnRoom_SessionEnded_ReportsTheEndOfTheSession()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        EndSessionOnNextRequest(guest);

        await guest.RestoreOwnRoom();

        Assert.Equal(1, _sessionEndCount);
    }

    [Fact]
    public async Task AcceptInvitation_SessionEnded_ReportsTheEndOfTheSession()
    {
        PrivateRoomViewModel guest = ReceiveChallengeWithEndedSession();

        await guest.Invitation.Accept();

        Assert.Equal(1, _sessionEndCount);
    }

    [Fact]
    public async Task DeclineInvitation_SessionEnded_ReportsTheEndOfTheSession()
    {
        PrivateRoomViewModel guest = ReceiveChallengeWithEndedSession();

        await guest.Invitation.Decline();

        Assert.Equal(1, _sessionEndCount);
    }

    [Fact]
    public async Task ToggleReady_ServerHasNoSuchMember_TakesThePlayerOutWithANotice()
    {
        PrivateRoomViewModel guest = await JoinAndWait();
        _bench.Rooms.Failure = CreateRejection(RoomRejection.NotInRoom);

        await guest.ToggleReady();

        Assert.Equal((false, Strings.RoomNoLongerInNotice), (guest.IsInRoom, guest.NoticeText));
    }

    [Fact]
    public async Task StartMatch_ServerHasNoSuchRoom_TakesTheHostOutWithANotice()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithReadyGuest);
        _bench.Rooms.Failure = CreateRejection(RoomRejection.NotInRoom);

        await host.StartMatch();

        Assert.Equal((false, Strings.RoomNoLongerInNotice), (host.IsInRoom, host.NoticeText));
    }

    [Fact]
    public async Task ConfirmSheet_ChallengeRejectedWithoutARoom_ShowsTheErrorInTheSheet()
    {
        PrivateRoomViewModel host = _bench.CreateHost();
        await host.ChallengeFriend(_friend);
        _bench.Invitations.Failure = CreateRejection(RoomRejection.NotInRoom);

        await host.ConfirmSheet();

        Assert.Equal((true, Strings.RoomRequestFailed), (host.Sheet.IsOpen, host.Sheet.ErrorText));
    }

    [Fact]
    public async Task ConfirmSheet_ModeNotAvailable_AsksForAnotherChoice()
    {
        PrivateRoomViewModel host = _bench.CreateHost();
        _bench.Rooms.Failure = CreateRejection(RoomRejection.InvalidOptions);
        host.OpenCreateSheet();

        await host.ConfirmSheet();

        Assert.Equal(Strings.MatchSearchInvalidChoice, host.Sheet.ErrorText);
    }

    [Fact]
    public async Task JoinWithCode_KickedBeforeTheAnswer_StaysInTheMenuWithTheNotice()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        _bench.Rooms.NextRoom = _roomWithGuest;
        PrivateRoomBench.TypeCode(guest);
        _bench.Rooms.RequestArrived = KickTheGuest;

        await guest.JoinWithCode();

        Assert.Equal((false, DescribeKick()), (guest.IsInRoom, guest.NoticeText));
    }

    [Fact]
    public async Task JoinWithCode_AnotherRoomClosedBeforeTheAnswer_ShowsTheRoom()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        _bench.Rooms.NextRoom = _roomWithGuest;
        PrivateRoomBench.TypeCode(guest);
        _bench.Rooms.RequestArrived = () => _bench.Rooms.RaiseRoomClosed(OtherCode, RoomCloseReason.Kicked);

        await guest.JoinWithCode();

        Assert.True(guest.IsInRoom);
    }

    [Fact]
    public async Task JoinWithCode_AfterAnAttemptThatWasKicked_ShowsTheRoom()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        _bench.Rooms.NextRoom = _roomWithGuest;
        PrivateRoomBench.TypeCode(guest);
        _bench.Rooms.RequestArrived = KickTheGuest;
        await guest.JoinWithCode();
        _bench.Rooms.RequestArrived = null;
        PrivateRoomBench.TypeCode(guest);

        await guest.JoinWithCode();

        Assert.True(guest.IsInRoom);
    }

    [Fact]
    public async Task RoomClosed_ShownRoomDuringAnotherJoin_TakesThePlayerOut()
    {
        PrivateRoomViewModel guest = await JoinAndWait();
        guest.JoinDialog.IsSending = true;

        KickTheGuest();

        Assert.Equal((false, DescribeKick()), (guest.IsInRoom, guest.NoticeText));
    }

    [Fact]
    public async Task ToggleReady_KickedBeforeTheAnswer_StaysOutOfTheRoom()
    {
        PrivateRoomViewModel guest = await JoinAndWait();
        _bench.Rooms.RequestArrived = KickTheGuest;

        await guest.ToggleReady();

        Assert.False(guest.IsInRoom);
    }

    [Fact]
    public async Task ConfirmSheet_RoomLostBeforeTheAnswer_StaysOutOfTheRoom()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_hostAlone);
        host.OpenChangeSheet();
        _bench.Rooms.RequestArrived = _bench.Rooms.RaiseMatchTakenOver;

        await host.ConfirmSheet();

        Assert.False(host.IsInRoom);
    }

    [Fact]
    public async Task ConfirmSheet_ChangedSettings_ShowsThem()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_hostAlone);
        PrivateRoomOptions fewWalls = PrivateRoomSampleFactory.ClassicOptions with
        {
            WallsPerPlayer = PrivateRoomSampleFactory.FewWalls,
        };
        _bench.Rooms.NextRoom = _hostAlone with { Options = fewWalls };
        host.OpenChangeSheet();

        await host.ConfirmSheet();

        Assert.Equal("6", host.WallsText);
    }

    [Fact]
    public async Task StartMatch_Started_KeepsTheButtonOff()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithReadyGuest);

        await host.StartMatch();

        Assert.False(host.CanStart);
    }

    [Fact]
    public async Task StartMatch_ServerFailed_TurnsTheButtonBackOn()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithReadyGuest);
        _bench.Rooms.Failure = new ServerErrorException();

        await host.StartMatch();

        Assert.True(host.CanStart);
    }

    [Fact]
    public async Task StartMatch_RoomLostAfterTheStart_TurnsTheButtonBackOnInTheNextRoom()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithReadyGuest);
        await host.StartMatch();
        _bench.Rooms.RaiseMatchTakenOver();
        host.OpenCreateSheet();

        await host.ConfirmSheet();

        Assert.True(host.CanStart);
    }

    [Fact]
    public async Task LeaveButtonKey_HostAlone_SaysCloseRoom()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_hostAlone);

        string buttonKey = host.LeaveButtonKey;

        Assert.Equal(nameof(Strings.RoomCloseRoom), buttonKey);
    }

    [Fact]
    public async Task LeaveButtonKey_HostWithGuest_SaysLeaveRoom()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithGuest);

        string buttonKey = host.LeaveButtonKey;

        Assert.Equal(nameof(Strings.RoomLeaveRoom), buttonKey);
    }

    [Fact]
    public async Task RoomUpdated_HostLeft_TellsTheNewHost()
    {
        PrivateRoomViewModel guest = await JoinAndWait();

        _bench.Rooms.RaiseRoomUpdated(_handedOverWithCompany);

        Assert.Equal(Strings.RoomNewHostNotice, guest.NoticeText);
    }

    [Fact]
    public async Task RoomUpdated_HostLeftTheGuestAlone_AsksToShareTheCode()
    {
        PrivateRoomViewModel guest = await JoinAndWait();

        _bench.Rooms.RaiseRoomUpdated(_handedOverRoom);

        Assert.Equal(Strings.RoomNewHostAloneNotice, guest.NoticeText);
    }

    [Fact]
    public async Task RoomUpdated_SomeoneJoinsTheLonelyNewHost_HidesTheNotice()
    {
        PrivateRoomViewModel guest = await JoinAndWait();
        _bench.Rooms.RaiseRoomUpdated(_handedOverRoom);

        _bench.Rooms.RaiseRoomUpdated(_handedOverWithCompany);

        Assert.False(guest.HasNotice);
    }

    [Fact]
    public async Task RoomUpdated_NewsOfTheRoomWithCompany_KeepsTheNotice()
    {
        PrivateRoomViewModel guest = await JoinAndWait();
        _bench.Rooms.RaiseRoomUpdated(_handedOverWithCompany);

        _bench.Rooms.RaiseRoomUpdated(_handedOverWithCompany);

        Assert.Equal(Strings.RoomNewHostNotice, guest.NoticeText);
    }

    [Fact]
    public async Task Leave_NewHostWithTheNoticeOpen_TakesNoNoticeToTheMenu()
    {
        PrivateRoomViewModel guest = await JoinAndWait();
        _bench.Rooms.RaiseRoomUpdated(_handedOverRoom);

        await guest.Leave();

        Assert.Empty(guest.NoticeText);
    }

    [Fact]
    public async Task RoomUpdated_HostChangedTheSettingsAndLeft_HidesTheSettingsNotice()
    {
        PrivateRoomViewModel guest = await JoinAndWait();
        var fewerWalls = new PrivateRoomOptions(
            PrivateRoomGameMode.Classic,
            PrivateRoomSampleFactory.FewWalls,
            PrivateRoomSampleFactory.FiveMinutes);
        _bench.Rooms.RaiseRoomUpdated(PrivateRoomSampleFactory.CreateWithGuestAndOptions(fewerWalls));

        _bench.Rooms.RaiseRoomUpdated(_handedOverRoom);

        Assert.False(guest.HasSettingsNotice);
    }

    [Fact]
    public async Task RoomUpdated_SameHost_ShowsNoNotice()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_hostAlone);

        _bench.Rooms.RaiseRoomUpdated(_roomWithGuest);

        Assert.False(host.HasNotice);
    }

    private static RoomRejectedException CreateRejection(RoomRejection rejection)
    {
        return new RoomRejectedException(rejection, TimeSpan.Zero, new InvalidOperationException());
    }

    private static string DescribeKick()
    {
        return Strings.RoomKickedNoticeFormat.Replace(
            "{0}",
            PrivateRoomSampleFactory.HostNickname,
            StringComparison.Ordinal);
    }

    private async Task<PrivateRoomViewModel> JoinAndWait()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        _bench.Time.Advance(PrivateRoomViewModel.PauseBeforeReadyChange);
        return guest;
    }

    private void KickTheGuest()
    {
        _bench.Rooms.RaiseRoomClosed(PrivateRoomSampleFactory.Code, RoomCloseReason.Kicked);
    }

    private void EndSessionOnNextRequest(PrivateRoomViewModel room)
    {
        room.SessionEnded += CountSessionEnd;
        room.Invitation.SessionEnded += CountSessionEnd;
        _bench.Rooms.Failure = new InvalidSessionException();
        _bench.Invitations.Failure = new InvalidSessionException();
    }

    private PrivateRoomViewModel ReceiveChallengeWithEndedSession()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        EndSessionOnNextRequest(guest);
        _bench.Invitations.RaiseInvitationStarted(
            PrivateRoomSampleFactory.HostNickname,
            PrivateRoomSampleFactory.ClassicOptions,
            _invitationTime);
        _bench.Time.Advance(RoomInvitationViewModel.PauseBeforeAnswer);
        return guest;
    }

    private void CountSessionEnd(object? sender, EventArgs e)
    {
        _sessionEndCount++;
    }
}
