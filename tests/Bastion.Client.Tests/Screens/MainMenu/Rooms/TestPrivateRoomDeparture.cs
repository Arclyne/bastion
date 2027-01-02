using System;
using System.Linq;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Rooms;
using Bastion.Client.Screens.MainMenu.Rooms.Invitations;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Rooms;

public sealed class TestPrivateRoomDeparture : IDisposable
{
    private const int NewerVersion = 5;
    private const int OlderVersion = 4;
    private const int AttemptCount = 3;
    private const int InvitationSeconds = 60;
    private const string OtherCode = "R4WZ9K";

    private static readonly TimeSpan _invitationTime = TimeSpan.FromSeconds(InvitationSeconds);

    private static readonly PrivateRoom _roomWithGuest = PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: false);
    private static readonly PrivateRoom _readyRoom = PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: true);

    private readonly PrivateRoomBench _bench = new();
    private Task _secondLeave = Task.CompletedTask;
    private int _sessionEndCount;

    public void Dispose()
    {
        _bench.Dispose();
    }

    [Fact]
    public async Task Leave_Confirmed_GoesBackToTheMenu()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);

        await guest.Leave();

        Assert.False(guest.IsInRoom);
    }

    [Fact]
    public async Task Leave_WaitingForTheServer_KeepsTheRoomOnTheScreen()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        bool isInRoomWhileLeaving = false;
        _bench.Rooms.LeaveArrived = () => isInRoomWhileLeaving = guest.IsInRoom;

        await guest.Leave();

        Assert.True(isInRoomWhileLeaving);
    }

    [Fact]
    public async Task Leave_WaitingForTheServer_TurnsTheButtonOff()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        bool canLeaveWhileLeaving = true;
        _bench.Rooms.LeaveArrived = () => canLeaveWhileLeaving = guest.CanLeave;

        await guest.Leave();

        Assert.False(canLeaveWhileLeaving);
    }

    [Fact]
    public async Task Leave_SecondClickWhileLeaving_AsksOnce()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        _bench.Rooms.LeaveArrived = () => LeaveAgainOnce(guest);
        await guest.Leave();

        await _secondLeave;

        Assert.Equal(1, _bench.Rooms.LeaveCount);
    }

    [Fact]
    public async Task Leave_FirstAnswerLost_TriesAgainAndLeaves()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        FailLeaves(1);

        await LeaveThroughRetries(guest);

        Assert.Equal((false, 2), (guest.IsInRoom, _bench.Rooms.LeaveCount));
    }

    [Fact]
    public async Task Leave_FirstAnswerLost_WaitsBeforeTryingAgain()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        FailLeaves(1);
        Task leaving = guest.Leave();

        await _bench.WaitUntilRetrying(leaving);

        Assert.Equal(1, _bench.Rooms.LeaveCount);
    }

    [Fact]
    public async Task Leave_AfterAFailedLeave_HidesTheOldError()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        FailLeaves(AttemptCount);
        await LeaveThroughRetries(guest);
        string errorWhileLeaving = Strings.RoomLeaveFailed;
        _bench.Rooms.LeaveArrived = () => errorWhileLeaving = guest.ErrorText;

        await guest.Leave();

        Assert.Empty(errorWhileLeaving);
    }

    [Fact]
    public async Task Leave_NeverAnswered_StaysInTheRoomAndSaysSo()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        FailLeaves(AttemptCount);

        await LeaveThroughRetries(guest);

        Assert.Equal((true, Strings.RoomLeaveFailed), (guest.IsInRoom, guest.ErrorText));
    }

    [Fact]
    public async Task Leave_NeverAnswered_StopsAfterThreeAttempts()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        FailLeaves(AttemptCount + 1);

        await LeaveThroughRetries(guest);

        Assert.Equal(AttemptCount, _bench.Rooms.LeaveCount);
    }

    [Fact]
    public async Task Leave_NeverAnswered_TurnsTheButtonBackOn()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        FailLeaves(AttemptCount);

        await LeaveThroughRetries(guest);

        Assert.True(guest.CanLeave);
    }

    [Fact]
    public async Task Leave_RoomGoneBetweenAttempts_StopsAsking()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        FailLeaves(AttemptCount);
        _bench.Rooms.LeaveArrived = _bench.Rooms.RaiseMatchTakenOver;

        await guest.Leave();

        Assert.Equal((1, string.Empty), (_bench.Rooms.LeaveCount, guest.ErrorText));
    }

    [Fact]
    public async Task Leave_SessionEnded_ReportsTheEndOfTheSession()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        guest.SessionEnded += CountSessionEnd;
        _bench.Rooms.LeaveFailures.Enqueue(new InvalidSessionException());

        await guest.Leave();

        Assert.Equal((1, 1), (_sessionEndCount, _bench.Rooms.LeaveCount));
    }

    [Fact]
    public async Task Leave_AnotherRoomShownBetweenAttempts_StaysInTheOtherRoom()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        OfferOtherRoom();
        FailLeaves(1);
        Task leaving = guest.Leave();
        await _bench.WaitUntilRetrying(leaving);
        await guest.Invitation.Accept();

        await _bench.FinishThroughRetries(leaving);

        Assert.Equal((true, OtherCode, 1), (guest.IsInRoom, guest.Code, _bench.Rooms.LeaveCount));
    }

    [Fact]
    public async Task JoinWithCode_UpdateBeforeTheAnswer_ShowsTheUpdate()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        PrivateRoomBench.TypeCode(guest);
        _bench.Rooms.NextRoom = _roomWithGuest with { Version = OlderVersion };
        PrivateRoom newerRoom = _readyRoom with { Version = NewerVersion };
        _bench.Rooms.RequestArrived = () => _bench.Rooms.RaiseRoomUpdated(newerRoom);

        await guest.JoinWithCode();

        Assert.True(guest.IsOwnReady);
    }

    [Fact]
    public async Task JoinWithCode_LateUpdateOfAnotherRoom_ShowsTheJoinedRoom()
    {
        PrivateRoomViewModel guest = _bench.CreateGuest();
        _bench.Rooms.RaiseRoomUpdated(_readyRoom with { Code = OtherCode, Version = NewerVersion });
        PrivateRoomBench.TypeCode(guest);
        _bench.Rooms.NextRoom = _roomWithGuest;

        await guest.JoinWithCode();

        Assert.Equal((PrivateRoomSampleFactory.Code, false), (guest.Code, guest.IsOwnReady));
    }

    [Fact]
    public async Task RoomUpdated_OlderState_IsIgnored()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_readyRoom with { Version = NewerVersion });

        _bench.Rooms.RaiseRoomUpdated(_roomWithGuest with { Version = OlderVersion });

        Assert.True(host.CanStart);
    }

    [Fact]
    public async Task RoomUpdated_NewerState_IsShown()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_readyRoom with { Version = OlderVersion });

        _bench.Rooms.RaiseRoomUpdated(_roomWithGuest with { Version = NewerVersion });

        Assert.False(host.CanStart);
    }

    [Fact]
    public async Task RoomUpdated_OlderSettings_DoesNotMarkThemAsChanged()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest with { Version = NewerVersion });
        PrivateRoomOptions oldOptions = PrivateRoomSampleFactory.ClassicOptions with
        {
            WallsPerPlayer = PrivateRoomSampleFactory.FewWalls,
        };
        PrivateRoom oldRoom = _roomWithGuest with { Options = oldOptions, Version = OlderVersion };

        _bench.Rooms.RaiseRoomUpdated(oldRoom);

        Assert.False(guest.HasSettingsNotice);
    }

    [Fact]
    public async Task ToggleReady_AnswerOlderThanTheLastUpdate_KeepsTheUpdate()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        _bench.Time.Advance(PrivateRoomViewModel.PauseBeforeReadyChange);
        _bench.Rooms.NextRoom = _readyRoom with { Version = OlderVersion };
        PrivateRoom newerRoom = _roomWithGuest with { Version = NewerVersion };
        _bench.Rooms.RequestArrived = () => _bench.Rooms.RaiseRoomUpdated(newerRoom);

        await guest.ToggleReady();

        Assert.False(guest.IsOwnReady);
    }

    private void OfferOtherRoom()
    {
        _bench.Invitations.NextRoom = _roomWithGuest with { Code = OtherCode };
        _bench.Invitations.RaiseInvitationStarted(
            PrivateRoomSampleFactory.HostNickname,
            PrivateRoomSampleFactory.ClassicOptions,
            _invitationTime);
        _bench.Time.Advance(RoomInvitationViewModel.PauseBeforeAnswer);
    }

    private void FailLeaves(int failureCount)
    {
        foreach (int _ in Enumerable.Range(0, failureCount))
        {
            _bench.Rooms.LeaveFailures.Enqueue(new ConnectionLostException());
        }
    }

    private Task LeaveThroughRetries(PrivateRoomViewModel guest)
    {
        Task leaving = guest.Leave();
        return _bench.FinishThroughRetries(leaving);
    }

    private void LeaveAgainOnce(PrivateRoomViewModel guest)
    {
        _bench.Rooms.LeaveArrived = null;
        _secondLeave = guest.Leave();
    }

    private void CountSessionEnd(object? sender, EventArgs e)
    {
        _sessionEndCount++;
    }
}
