using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Screens.MainMenu.Rooms;
using Bastion.Client.Screens.MainMenu.Rooms.Invitations;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Rooms;

public sealed class TestPrivateRoomLostAnswers : IDisposable
{
    private const int NewerVersion = 5;
    private const int InvitationSeconds = 60;

    private static readonly TimeSpan _invitationTime = TimeSpan.FromSeconds(InvitationSeconds);
    private static readonly PrivateRoom _hostAlone = PrivateRoomSampleFactory.CreateHostAlone();
    private static readonly PrivateRoom _hostWithInvitee = PrivateRoomSampleFactory.CreateHostWithInvitee();
    private static readonly PrivateRoom _roomWithGuest = PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: false);
    private static readonly PrivateRoom _readyRoom = PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: true);

    private static readonly PlayerTag _friend =
        new(PrivateRoomSampleFactory.GuestNickname, PrivateRoomSampleFactory.GuestFriendCode);

    private readonly PrivateRoomBench _bench = new();
    private int _roomGoneCount;

    public void Dispose()
    {
        _bench.Dispose();
    }

    [Fact]
    public async Task ConfirmSheet_CreatedButAnswerLost_ShowsTheRoom()
    {
        PrivateRoomViewModel host = _bench.CreateHost();
        host.OpenCreateSheet();
        LoseNextAnswer(_hostAlone);

        await host.ConfirmSheet();

        Assert.Equal((true, false, string.Empty), (host.IsInRoom, host.Sheet.IsOpen, host.ErrorText));
    }

    [Fact]
    public async Task ConfirmSheet_ServerFailedAfterCreating_ShowsTheRoom()
    {
        PrivateRoomViewModel host = _bench.CreateHost();
        host.OpenCreateSheet();
        _bench.Rooms.RequestFailures.Enqueue(new ServerErrorException());
        _bench.Rooms.OwnRoom = OwnRoom.CreateInRoom(_hostAlone);

        await host.ConfirmSheet();

        Assert.True(host.IsInRoom);
    }

    [Fact]
    public async Task ConfirmSheet_NotCreatedAndAnswerLost_KeepsTheSheetWithTheError()
    {
        PrivateRoomViewModel host = _bench.CreateHost();
        host.OpenCreateSheet();
        LoseNextAnswerOutsideRoom();

        await host.ConfirmSheet();

        Assert.Equal((true, Strings.RoomRequestFailed), (host.Sheet.IsOpen, host.Sheet.ErrorText));
    }

    [Fact]
    public async Task ConfirmSheet_ServerUnreachable_DoesNotAskForTheRoom()
    {
        PrivateRoomViewModel host = _bench.CreateHost();
        host.OpenCreateSheet();
        _bench.Rooms.RequestFailures.Enqueue(new ServerUnreachableException());

        await host.ConfirmSheet();

        Assert.Equal(0, _bench.Rooms.LookupCount);
    }

    [Fact]
    public async Task ConfirmSheet_ChangedButAnswerLost_ClosesTheSheet()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_hostAlone);
        host.OpenChangeSheet();
        LoseNextAnswer(_hostAlone with { Version = NewerVersion });

        await host.ConfirmSheet();

        Assert.False(host.Sheet.IsOpen);
    }

    [Fact]
    public async Task ConfirmSheet_NotChangedAndAnswerLost_KeepsTheSheetWithTheError()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_hostAlone);
        host.OpenChangeSheet();
        PrivateRoomOptions otherOptions = PrivateRoomSampleFactory.ClassicOptions with
        {
            WallsPerPlayer = PrivateRoomSampleFactory.FewWalls,
        };
        LoseNextAnswer(_hostAlone with { Options = otherOptions });

        await host.ConfirmSheet();

        Assert.Equal((true, Strings.RoomRequestFailed), (host.Sheet.IsOpen, host.Sheet.ErrorText));
    }

    [Fact]
    public async Task ConfirmSheet_ChallengeSentButAnswerLost_ShowsTheRoomWithoutError()
    {
        PrivateRoomViewModel host = await OpenChallengeSheet();
        LoseNextInvitationAnswer(_hostWithInvitee);

        await host.ConfirmSheet();

        Assert.Equal((true, string.Empty), (host.IsInRoom, host.ErrorText));
    }

    [Fact]
    public async Task ConfirmSheet_RoomCreatedWithoutTheChallenge_ShowsTheRoomWithTheError()
    {
        PrivateRoomViewModel host = await OpenChallengeSheet();
        LoseNextInvitationAnswer(_hostAlone);

        await host.ConfirmSheet();

        Assert.Equal(
            (true, false, Strings.RoomRequestFailed),
            (host.IsInRoom, host.Sheet.IsOpen, host.ErrorText));
    }

    [Fact]
    public async Task ChallengeFriend_InvitedButAnswerLost_ShowsNoError()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_hostAlone);
        LoseNextInvitationAnswer(_hostWithInvitee);

        await host.ChallengeFriend(_friend);

        Assert.Empty(host.ErrorText);
    }

    [Fact]
    public async Task ChallengeFriend_NotInvitedAndAnswerLost_ShowsTheError()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_hostAlone);
        LoseNextInvitationAnswer(_hostAlone);

        await host.ChallengeFriend(_friend);

        Assert.Equal(Strings.RoomRequestFailed, host.ErrorText);
    }

    [Fact]
    public async Task JoinWithCode_JoinedButAnswerLost_ShowsTheRoom()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        PrivateRoomBench.TypeCode(guest);
        LoseNextAnswer(_roomWithGuest);

        await guest.JoinWithCode();

        Assert.Equal((true, false), (guest.IsInRoom, guest.JoinDialog.IsOpen));
    }

    [Fact]
    public async Task JoinWithCode_ServerFailedAfterJoining_ShowsTheRoom()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        PrivateRoomBench.TypeCode(guest);
        _bench.Rooms.RequestFailures.Enqueue(new ServerErrorException());
        _bench.Rooms.OwnRoom = OwnRoom.CreateInRoom(_roomWithGuest);

        await guest.JoinWithCode();

        Assert.True(guest.IsInRoom);
    }

    [Fact]
    public async Task JoinWithCode_NotJoinedAndAnswerLost_DoesNotLookForAMatch()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        guest.RoomGone += CountRoomGone;
        PrivateRoomBench.TypeCode(guest);
        LoseNextAnswerOutsideRoom();

        await guest.JoinWithCode();

        Assert.Equal(0, _roomGoneCount);
    }

    [Fact]
    public async Task JoinWithCode_NotJoinedAndAnswerLost_KeepsTheDialogWithTheError()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        PrivateRoomBench.TypeCode(guest);
        LoseNextAnswerOutsideRoom();

        await guest.JoinWithCode();

        Assert.Equal((true, Strings.RoomRequestFailed), (guest.JoinDialog.IsOpen, guest.JoinDialog.ErrorText));
    }

    [Fact]
    public async Task ToggleReady_MarkedButAnswerLost_ShowsThePlayerReady()
    {
        PrivateRoomViewModel guest = await JoinAndWait();
        LoseNextAnswer(_readyRoom);

        await guest.ToggleReady();

        Assert.Equal((true, string.Empty), (guest.IsOwnReady, guest.ErrorText));
    }

    [Fact]
    public async Task ToggleReady_NotMarkedAndAnswerLost_ShowsTheError()
    {
        PrivateRoomViewModel guest = await JoinAndWait();
        LoseNextAnswer(_roomWithGuest);

        await guest.ToggleReady();

        Assert.Equal((false, Strings.RoomRequestFailed), (guest.IsOwnReady, guest.ErrorText));
    }

    [Fact]
    public async Task ToggleReady_LookupAlsoFails_ShowsTheErrorAndKeepsTheRoom()
    {
        PrivateRoomViewModel guest = await JoinAndWait();
        _bench.Rooms.Failure = new ConnectionLostException();

        await guest.ToggleReady();

        Assert.Equal((true, Strings.RoomRequestFailed), (guest.IsInRoom, guest.ErrorText));
    }

    [Fact]
    public async Task ToggleReady_NoLongerInRoomAndAnswerLost_LeavesTheRoomView()
    {
        PrivateRoomViewModel guest = await JoinAndWait();
        LoseNextAnswerOutsideRoom();

        await guest.ToggleReady();

        Assert.Equal((false, Strings.RoomNoLongerInNotice), (guest.IsInRoom, guest.NoticeText));
    }

    [Fact]
    public async Task ConfirmKick_KickedButAnswerLost_ShowsNoError()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithGuest);
        host.AskToKick(PrivateRoomSampleFactory.GuestNickname);
        LoseNextAnswer(_hostAlone);

        await host.ConfirmKick();

        Assert.Equal((true, string.Empty), (host.IsAlone, host.ErrorText));
    }

    [Fact]
    public async Task ConfirmKick_NotKickedAndAnswerLost_ShowsTheError()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithGuest);
        host.AskToKick(PrivateRoomSampleFactory.GuestNickname);
        LoseNextAnswer(_roomWithGuest);

        await host.ConfirmKick();

        Assert.Equal(Strings.RoomRequestFailed, host.ErrorText);
    }

    [Fact]
    public async Task ConfirmKick_NotKickedAndAnswerLost_ShowsTheActualRoom()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithGuest);
        host.AskToKick(PrivateRoomSampleFactory.GuestNickname);
        LoseNextAnswer(_readyRoom);

        await host.ConfirmKick();

        Assert.True(host.CanStart);
    }

    [Fact]
    public async Task StartMatch_ServerUnreachable_ShowsTheErrorWithoutAsking()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_readyRoom);
        var cause = new InvalidOperationException();
        _bench.Rooms.RequestFailures.Enqueue(new ServerUnreachableException(cause));

        await host.StartMatch();

        Assert.Equal((Strings.RoomRequestFailed, 0), (host.ErrorText, _bench.Rooms.LookupCount));
    }

    [Fact]
    public async Task StartMatch_ServerFailedAndNotStarted_ShowsTheError()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_readyRoom);
        _bench.Rooms.RequestFailures.Enqueue(new ServerErrorException());
        _bench.Rooms.OwnRoom = OwnRoom.CreateInRoom(_readyRoom);

        await host.StartMatch();

        Assert.Equal(Strings.RoomRequestFailed, host.ErrorText);
    }

    [Fact]
    public async Task StartMatch_StartedButAnswerLost_LooksForTheMatch()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_readyRoom);
        host.RoomGone += CountRoomGone;
        LoseNextAnswerOutsideRoom();

        await host.StartMatch();

        Assert.Equal((false, 1), (host.IsInRoom, _roomGoneCount));
    }

    [Fact]
    public async Task StartMatch_NotStartedAndAnswerLost_LetsTheHostTryAgain()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_readyRoom);
        LoseNextAnswer(_readyRoom);

        await host.StartMatch();

        Assert.Equal((true, Strings.RoomRequestFailed), (host.CanStart, host.ErrorText));
    }

    [Fact]
    public async Task ToggleReady_RejectedOutsideTheRoom_LooksForTheMatch()
    {
        PrivateRoomViewModel guest = await JoinAndWait();
        guest.RoomGone += CountRoomGone;
        var cause = new InvalidOperationException();
        var rejection = new RoomRejectedException(RoomRejection.NotInRoom, TimeSpan.Zero, cause);
        _bench.Rooms.RequestFailures.Enqueue(rejection);

        await guest.ToggleReady();

        Assert.Equal(1, _roomGoneCount);
    }

    [Fact]
    public async Task ConfirmSheet_AlreadySeatedInAForgottenRoom_ShowsThatRoom()
    {
        PrivateRoomViewModel host = _bench.CreateHost();
        host.OpenCreateSheet();
        RejectNextRequestAsSeated();

        await host.ConfirmSheet();

        Assert.Equal((true, false), (host.IsInRoom, host.Sheet.IsOpen));
    }

    [Fact]
    public async Task JoinWithCode_AlreadySeatedInAForgottenRoom_ShowsThatRoom()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        PrivateRoomBench.TypeCode(guest);
        RejectNextRequestAsSeated();

        await guest.JoinWithCode();

        Assert.Equal((true, false), (guest.IsInRoom, guest.JoinDialog.IsOpen));
    }

    [Fact]
    public async Task ToggleReady_RejectedOutsideTheRoom_LeavesNoErrorBehind()
    {
        PrivateRoomViewModel guest = await JoinAndWait();
        var cause = new InvalidOperationException();
        var rejection = new RoomRejectedException(RoomRejection.NotInRoom, TimeSpan.Zero, cause);
        _bench.Rooms.RequestFailures.Enqueue(rejection);

        await guest.ToggleReady();

        Assert.Empty(guest.ErrorText);
    }

    [Fact]
    public async Task RestoreOwnRoom_AfterDisconnection_ShowsTheRoomWithoutTheNotice()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        _bench.Rooms.RaiseDisconnected();
        _bench.Rooms.OwnRoom = OwnRoom.CreateInRoom(_roomWithGuest);

        await guest.RestoreOwnRoom();

        Assert.Equal((true, string.Empty), (guest.IsInRoom, guest.NoticeText));
    }

    [Fact]
    public async Task RestoreOwnRoom_SeatLostAfterDisconnection_SaysSo()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        _bench.Rooms.RaiseDisconnected();

        await guest.RestoreOwnRoom();

        Assert.Equal((false, Strings.RoomNoLongerInNotice), (guest.IsInRoom, guest.NoticeText));
    }

    [Fact]
    public async Task RestoreOwnRoom_NeverInARoom_ShowsNoNotice()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();

        await guest.RestoreOwnRoom();

        Assert.False(guest.HasNotice);
    }

    [Fact]
    public async Task RestoreOwnRoom_AnotherRoomVisitedSinceTheLoss_ShowsNoNotice()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        _bench.Rooms.RaiseDisconnected();
        PrivateRoomBench.TypeCode(guest);
        await guest.JoinWithCode();
        await guest.Leave();

        await guest.RestoreOwnRoom();

        Assert.False(guest.HasNotice);
    }

    [Fact]
    public async Task RestoreAfterReconnection_DeviceOutsideRooms_DoesNotAsk()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        _bench.Rooms.OwnRoom = OwnRoom.CreateInRoom(_roomWithGuest);

        await guest.RestoreAfterReconnection();

        Assert.Equal((false, 0), (guest.IsInRoom, _bench.Rooms.LookupCount));
    }

    [Fact]
    public async Task RestoreAfterReconnection_RoomLost_ShowsTheRoom()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        _bench.Rooms.RaiseDisconnected();
        _bench.Rooms.OwnRoom = OwnRoom.CreateInRoom(_roomWithGuest);

        await guest.RestoreAfterReconnection();

        Assert.True(guest.IsInRoom);
    }

    [Fact]
    public async Task RestoreAfterReconnection_RoomStillShown_AsksForTheRoom()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        _bench.Rooms.OwnRoom = OwnRoom.CreateInRoom(_roomWithGuest);

        await guest.RestoreAfterReconnection();

        Assert.Equal(1, _bench.Rooms.LookupCount);
    }

    [Fact]
    public async Task RestoreAfterReconnection_LastLookupUnanswered_AsksAgain()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        _bench.Rooms.Failure = new ConnectionLostException();
        await guest.RestoreOwnRoom();
        _bench.Rooms.Failure = null;
        _bench.Rooms.OwnRoom = OwnRoom.CreateInRoom(_roomWithGuest);

        await guest.RestoreAfterReconnection();

        Assert.True(guest.IsInRoom);
    }

    [Fact]
    public async Task RestoreAfterReconnection_LookupAnsweredSince_DoesNotAskAgain()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        _bench.Rooms.Failure = new ConnectionLostException();
        await guest.RestoreOwnRoom();
        _bench.Rooms.Failure = null;
        await guest.RestoreOwnRoom();
        _bench.Rooms.OwnRoom = OwnRoom.CreateInRoom(_roomWithGuest);

        await guest.RestoreAfterReconnection();

        Assert.False(guest.IsInRoom);
    }

    [Fact]
    public async Task RestoreAfterReconnection_LostAgainBeforeAsking_ShowsTheRoom()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        _bench.Rooms.RaiseDisconnected();
        _bench.Rooms.RaiseDisconnected();
        _bench.Rooms.OwnRoom = OwnRoom.CreateInRoom(_roomWithGuest);

        await guest.RestoreAfterReconnection();

        Assert.True(guest.IsInRoom);
    }

    [Fact]
    public async Task RestoreAfterReconnection_LossAlreadyChecked_DoesNotAskAgain()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        _bench.Rooms.RaiseDisconnected();
        await guest.RestoreAfterReconnection();

        await guest.RestoreAfterReconnection();

        Assert.Equal(1, _bench.Rooms.LookupCount);
    }

    [Fact]
    public async Task RestoreOwnRoom_JoinDialogOpen_ClosesTheDialog()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        guest.OpenJoinDialog();
        _bench.Rooms.OwnRoom = OwnRoom.CreateInRoom(_roomWithGuest);

        await guest.RestoreOwnRoom();

        Assert.False(guest.JoinDialog.IsOpen);
    }

    [Fact]
    public async Task AcceptInvitation_SeatedButAnswerLost_ShowsTheRoomAndHidesTheToast()
    {
        PrivateRoomViewModel guest = CreateInvitedGuest();
        _bench.Invitations.Failure = new ConnectionLostException();
        _bench.Rooms.OwnRoom = OwnRoom.CreateInRoom(_roomWithGuest);

        await guest.Invitation.Accept();

        await PrivateRoomBench.WaitUntil(() => !guest.Invitation.IsToastVisible);
        Assert.Equal((true, false), (guest.IsInRoom, guest.Invitation.IsToastVisible));
    }

    [Fact]
    public async Task AcceptInvitation_ServerFailedAfterSeating_ShowsTheRoom()
    {
        PrivateRoomViewModel guest = CreateInvitedGuest();
        _bench.Invitations.Failure = new ServerErrorException();
        _bench.Rooms.OwnRoom = OwnRoom.CreateInRoom(_roomWithGuest);

        await guest.Invitation.Accept();

        await PrivateRoomBench.WaitUntil(() => guest.IsInRoom);
        Assert.True(guest.IsInRoom);
    }

    [Fact]
    public async Task AcceptInvitation_NotSeatedAndAnswerLost_KeepsTheToastWithTheError()
    {
        PrivateRoomViewModel guest = CreateInvitedGuest();
        _bench.Invitations.Failure = new ConnectionLostException();

        await guest.Invitation.Accept();

        Assert.Equal(
            (true, Strings.RoomInvitationFailed),
            (guest.Invitation.IsToastVisible, guest.Invitation.ErrorText));
    }

    private void LoseNextAnswer(PrivateRoom actualRoom)
    {
        _bench.Rooms.RequestFailures.Enqueue(new ConnectionLostException());
        _bench.Rooms.OwnRoom = OwnRoom.CreateInRoom(actualRoom);
    }

    private void LoseNextInvitationAnswer(PrivateRoom actualRoom)
    {
        _bench.Invitations.Failure = new ConnectionLostException();
        _bench.Rooms.OwnRoom = OwnRoom.CreateInRoom(actualRoom);
    }

    private void RejectNextRequestAsSeated()
    {
        var cause = new InvalidOperationException();
        var rejection = new RoomRejectedException(RoomRejection.InRoom, TimeSpan.Zero, cause);
        _bench.Rooms.RequestFailures.Enqueue(rejection);
        _bench.Rooms.OwnRoom = OwnRoom.CreateInRoom(_hostAlone);
    }

    private void LoseNextAnswerOutsideRoom()
    {
        _bench.Rooms.RequestFailures.Enqueue(new ConnectionLostException());
        _bench.Rooms.OwnRoom = OwnRoom.CreateOutsideRoom();
    }

    private async Task<PrivateRoomViewModel> OpenChallengeSheet()
    {
        PrivateRoomViewModel host = _bench.CreateHost();
        await host.ChallengeFriend(_friend);
        return host;
    }

    private async Task<PrivateRoomViewModel> JoinAndWait()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        _bench.Time.Advance(PrivateRoomViewModel.PauseBeforeReadyChange);
        return guest;
    }

    private PrivateRoomViewModel CreateInvitedGuest()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        _bench.Invitations.RaiseInvitationStarted(
            PrivateRoomSampleFactory.HostNickname,
            PrivateRoomSampleFactory.ClassicOptions,
            _invitationTime);
        _bench.Time.Advance(RoomInvitationViewModel.PauseBeforeAnswer);
        return guest;
    }

    private void CountRoomGone(object? sender, EventArgs e)
    {
        _roomGoneCount++;
    }
}
