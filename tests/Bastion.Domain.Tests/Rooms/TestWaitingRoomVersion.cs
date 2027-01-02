using System;
using Bastion.Domain.Rooms;
using Xunit;

namespace Bastion.Domain.Tests.Rooms;

public sealed class TestWaitingRoomVersion
{
    private const int GuestAccountId = 8;
    private const string GuestNickname = "pedro_peon";
    private const int InviteeAccountId = 9;
    private const string InviteeNickname = "luis_quo";
    private const int NewcomerAccountId = 10;
    private const string NewcomerNickname = "sofia_salto";

    private static readonly DateTime _now = new(2027, 1, 1, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _later = _now.AddMinutes(1);

    private readonly WaitingRoom _room = RoomSampleFactory.CreateFourPlayerRoom();

    public TestWaitingRoomVersion()
    {
        _room.Admit(new RoomMember(GuestAccountId, GuestNickname));
        Invite(InviteeAccountId, InviteeNickname);
    }

    [Fact]
    public void Admit_Newcomer_RaisesTheVersion()
    {
        var newcomer = new RoomMember(NewcomerAccountId, NewcomerNickname);

        CheckVersionRises(room => room.Admit(newcomer));
    }

    [Fact]
    public void Invite_Newcomer_RaisesTheVersion()
    {
        var newcomer = new RoomMember(NewcomerAccountId, NewcomerNickname);

        CheckVersionRises(room => room.Invite(new RoomInvitation(newcomer, _now)));
    }

    [Fact]
    public void AdmitInvitee_PendingInvitation_RaisesTheVersion()
    {
        CheckVersionRises(room => room.AdmitInvitee(InviteeAccountId));
    }

    [Fact]
    public void WithdrawInvitation_PendingInvitation_RaisesTheVersion()
    {
        CheckVersionRises(room => room.WithdrawInvitation(InviteeAccountId));
    }

    [Fact]
    public void RemoveExpiredInvitations_ExpiredInvitation_RaisesTheVersion()
    {
        CheckVersionRises(room => room.RemoveExpiredInvitations(_later));
    }

    [Fact]
    public void SetReady_Guest_RaisesTheVersion()
    {
        CheckVersionRises(room => room.SetReady(GuestAccountId, isReady: true));
    }

    [Fact]
    public void ChangeSettings_FewerWalls_RaisesTheVersion()
    {
        RoomSettings fewerWalls = _room.Settings with { WallsPerPlayer = RoomPolicy.MinimumWallsPerPlayer };

        CheckVersionRises(room => room.ChangeSettings(fewerWalls));
    }

    [Fact]
    public void Kick_Guest_RaisesTheVersion()
    {
        CheckVersionRises(room => room.Kick(GuestAccountId));
    }

    [Fact]
    public void MarkDisconnected_Guest_RaisesTheVersion()
    {
        CheckVersionRises(room => room.MarkDisconnected(GuestAccountId, _now));
    }

    [Fact]
    public void MarkReconnected_Guest_RaisesTheVersion()
    {
        CheckVersionRises(room => room.MarkReconnected(GuestAccountId));
    }

    [Fact]
    public void PassHostToNextMember_Guest_RaisesTheVersion()
    {
        CheckVersionRises(room => room.PassHostToNextMember());
    }

    [Fact]
    public void Remove_Guest_RaisesTheVersion()
    {
        CheckVersionRises(room => room.Remove(GuestAccountId));
    }

    private void Invite(int accountId, string nickname)
    {
        var invitee = new RoomMember(accountId, nickname);
        var invitation = new RoomInvitation(invitee, _now);
        _room.Invite(invitation);
    }

    private void CheckVersionRises(Action<WaitingRoom> change)
    {
        int previousVersion = _room.Version;

        change(_room);

        Assert.True(_room.Version > previousVersion);
    }
}
