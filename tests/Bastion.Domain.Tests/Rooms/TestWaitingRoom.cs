using System;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.Rooms;
using Xunit;

namespace Bastion.Domain.Tests.Rooms;

public sealed class TestWaitingRoom
{
    private const int GuestAccountId = 8;
    private const string GuestNickname = "pedro_peon";
    private const int ThirdAccountId = 9;
    private const string ThirdNickname = "luis_quo";
    private const int FourthAccountId = 10;
    private const string FourthNickname = "sofia_salto";
    private const int FirstSeatIndex = 0;
    private const int SecondSeatIndex = 1;
    private const int SecondMemberPosition = 1;
    private const int RoomId = 3;
    private const string RoomCode = "K7MTQ3";
    private const int SeatedHostAccountId = 7;
    private const string HostNickname = "marta_muros";
    private const string UnregisteredNickname = "Guest#4821";
    private const string OtherUnregisteredNickname = "Guest#4822";

    [Fact]
    public void Constructor_Host_SitsReadyInFirstSeat()
    {
        (int SeatIndex, bool IsReady) expectedSeat = (FirstSeatIndex, true);
        var identity = new RoomIdentity(RoomId, RoomCode);
        RoomSettings settings = RoomSampleFactory.CreateTwoPlayerSettings();
        var host = new RoomMember(SeatedHostAccountId, HostNickname);

        _ = new WaitingRoom(identity, settings, host);

        Assert.Equal(expectedSeat, (host.SeatIndex, host.IsReady));
    }

    [Fact]
    public void Admit_Guest_TakesNextSeatNotReady()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        RoomMember guest = CreateGuest();
        (int SeatIndex, bool IsReady) expectedSeat = (SecondSeatIndex, false);

        room.Admit(guest);

        Assert.Equal(expectedSeat, (guest.SeatIndex, guest.IsReady));
    }

    [Fact]
    public void Admit_FullRoom_ThrowsInvalidOperationException()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        AdmitGuest(room);
        RoomMember third = CreateThird();

        Action admitThird = () => room.Admit(third);

        Assert.Throws<InvalidOperationException>(admitThird);
    }

    [Fact]
    public void Admit_PlayerAlreadySeated_ThrowsInvalidOperationException()
    {
        WaitingRoom room = RoomSampleFactory.CreateFourPlayerRoom();
        AdmitGuest(room);
        RoomMember repeatedGuest = CreateGuest();

        Action admitAgain = () => room.Admit(repeatedGuest);

        Assert.Throws<InvalidOperationException>(admitAgain);
    }

    [Fact]
    public void Admit_AfterMemberLeft_TakesFreedSeat()
    {
        WaitingRoom room = CreateFourPlayerRoomWithThreeMembers();
        room.Remove(GuestAccountId);
        var fourth = new RoomMember(FourthAccountId, FourthNickname);

        room.Admit(fourth);

        Assert.Equal(SecondSeatIndex, fourth.SeatIndex);
    }

    [Fact]
    public void IsReadyToStart_AllSeatsTakenAndReady_ReturnsTrue()
    {
        WaitingRoom room = CreateTwoPlayerRoomWithReadyGuest();

        bool isReadyToStart = room.IsReadyToStart();

        Assert.True(isReadyToStart);
    }

    [Fact]
    public void IsReadyToStart_MemberNotReady_ReturnsFalse()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        AdmitGuest(room);

        bool isReadyToStart = room.IsReadyToStart();

        Assert.False(isReadyToStart);
    }

    [Fact]
    public void IsReadyToStart_FreeSeat_ReturnsFalse()
    {
        WaitingRoom room = RoomSampleFactory.CreateFourPlayerRoom();
        AdmitGuest(room);
        room.SetReady(GuestAccountId, isReady: true);

        bool isReadyToStart = room.IsReadyToStart();

        Assert.False(isReadyToStart);
    }

    [Fact]
    public void SetReady_HostNotReady_KeepsHostReady()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();

        room.SetReady(RoomSampleFactory.HostAccountId, isReady: false);

        RoomMember host = room.Members.Single();
        Assert.True(host.IsReady);
    }

    [Fact]
    public void ChangeSettings_ReadyGuest_ClearsGuestReady()
    {
        WaitingRoom room = CreateTwoPlayerRoomWithReadyGuest();
        RoomSettings settings = RoomSampleFactory.CreateTwoPlayerSettings();

        room.ChangeSettings(settings);

        RoomMember guest = room.Members[SecondMemberPosition];
        Assert.False(guest.IsReady);
    }

    [Fact]
    public void ChangeSettings_FewerSeatsThanMembers_ThrowsInvalidOperationException()
    {
        WaitingRoom room = CreateFourPlayerRoomWithThreeMembers();
        RoomSettings settings = RoomSampleFactory.CreateTwoPlayerSettings();

        Action changeSettings = () => room.ChangeSettings(settings);

        Assert.Throws<InvalidOperationException>(changeSettings);
    }

    [Fact]
    public void ChangeSettings_FourToTwoSeats_SeatsMembersTogether()
    {
        WaitingRoom room = CreateFourPlayerRoomWithThreeMembers();
        room.Remove(GuestAccountId);
        RoomSettings settings = RoomSampleFactory.CreateTwoPlayerSettings();

        room.ChangeSettings(settings);

        RoomMember secondMember = room.Members[SecondMemberPosition];
        Assert.Equal(SecondSeatIndex, secondMember.SeatIndex);
    }

    [Fact]
    public void Remove_Host_ThrowsInvalidOperationException()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();

        Action removeHost = () => room.Remove(RoomSampleFactory.HostAccountId);

        Assert.Throws<InvalidOperationException>(removeHost);
    }

    [Fact]
    public void PassHostToNextMember_HostWithGuest_MakesGuestHost()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        AdmitGuest(room);

        room.PassHostToNextMember();

        Assert.Equal(GuestAccountId, room.HostAccountId);
    }

    [Fact]
    public void PassHostToNextMember_HostWithGuest_FreesHostSeat()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        AdmitGuest(room);

        room.PassHostToNextMember();

        Assert.Single(room.Members);
    }

    [Fact]
    public void PassHostToNextMember_GuestNotReady_MakesNewHostReady()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        AdmitGuest(room);

        room.PassHostToNextMember();

        Assert.True(room.Members.Single().IsReady);
    }

    [Fact]
    public void PassHostToNextMember_ThreeMembers_PassesToLowestSeat()
    {
        WaitingRoom room = CreateFourPlayerRoomWithThreeMembers();

        room.PassHostToNextMember();

        Assert.Equal(GuestAccountId, room.HostAccountId);
    }

    [Fact]
    public void PassHostToNextMember_UnregisteredPlayerInLowestSeat_PassesToRegisteredPlayer()
    {
        WaitingRoom room = RoomSampleFactory.CreateFourPlayerRoom();
        room.Admit(CreateUnregisteredPlayer());
        AdmitThird(room);

        room.PassHostToNextMember();

        Assert.Equal(ThirdAccountId, room.HostAccountId);
    }

    [Fact]
    public void PassHostToNextMember_OnlyUnregisteredPlayersLeft_PassesToLowestSeat()
    {
        WaitingRoom room = RoomSampleFactory.CreateFourPlayerRoom();
        var laterPlayer = new RoomMember(ThirdAccountId, OtherUnregisteredNickname);
        room.Admit(CreateUnregisteredPlayer());
        room.Admit(laterPlayer);

        room.PassHostToNextMember();

        Assert.Equal(FourthAccountId, room.HostAccountId);
    }

    [Fact]
    public void PassHostToNextMember_HostAlone_ThrowsInvalidOperationException()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();

        Action passHost = room.PassHostToNextMember;

        Assert.Throws<InvalidOperationException>(passHost);
    }

    [Fact]
    public void Kick_Guest_FreesTheSeat()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        AdmitGuest(room);

        room.Kick(GuestAccountId);

        Assert.False(room.IsFull());
    }

    [Fact]
    public void Kick_Guest_KeepsTheHost()
    {
        WaitingRoom room = CreateTwoPlayerRoomWithReadyGuest();

        room.Kick(GuestAccountId);

        Assert.Equal(SeatedHostAccountId, Assert.Single(room.Members).AccountId);
    }

    [Fact]
    public void Admit_FreedSeatInTheMiddle_KeepsTheMembersInSeatOrder()
    {
        WaitingRoom room = CreateFourPlayerRoomWithThreeMembers();
        room.Remove(GuestAccountId);

        room.Admit(new RoomMember(FourthAccountId, FourthNickname));

        int[] expectedAccountIds = [SeatedHostAccountId, FourthAccountId, ThirdAccountId];
        Assert.Equal(expectedAccountIds, room.Members.Select(member => member.AccountId));
    }

    [Fact]
    public void Kick_Guest_RemembersTheKick()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        AdmitGuest(room);

        room.Kick(GuestAccountId);

        Assert.True(room.HasKicked(GuestAccountId));
    }

    [Fact]
    public void Kick_PlayerWhoAlreadyLeft_RemembersTheKick()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();

        room.Kick(GuestAccountId);

        Assert.True(room.HasKicked(GuestAccountId));
    }

    [Fact]
    public void Kick_Host_ThrowsInvalidOperationException()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();

        Action kickHost = () => room.Kick(RoomSampleFactory.HostAccountId);

        Assert.Throws<InvalidOperationException>(kickHost);
    }

    [Fact]
    public void Admit_KickedGuest_ThrowsInvalidOperationException()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        room.Kick(GuestAccountId);
        RoomMember guest = CreateGuest();

        Action admitGuest = () => room.Admit(guest);

        Assert.Throws<InvalidOperationException>(admitGuest);
    }

    [Fact]
    public void FindMember_SeatedGuest_FindsTheGuest()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        AdmitGuest(room);

        Lookup<RoomMember> foundMember = room.FindMember(GuestNickname);

        Assert.Equal(GuestAccountId, foundMember.GetValue().AccountId);
    }

    [Fact]
    public void FindMember_UnknownNickname_FindsNothing()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();

        Lookup<RoomMember> foundMember = room.FindMember(GuestNickname);

        Assert.False(foundMember.IsFound);
    }

    private static WaitingRoom CreateFourPlayerRoomWithThreeMembers()
    {
        WaitingRoom room = RoomSampleFactory.CreateFourPlayerRoom();
        AdmitGuest(room);
        AdmitThird(room);
        return room;
    }

    private static void AdmitGuest(WaitingRoom room)
    {
        RoomMember guest = CreateGuest();
        room.Admit(guest);
    }

    private static RoomMember CreateGuest()
    {
        return new RoomMember(GuestAccountId, GuestNickname);
    }

    private static RoomMember CreateUnregisteredPlayer()
    {
        return new RoomMember(FourthAccountId, UnregisteredNickname);
    }

    private static void AdmitThird(WaitingRoom room)
    {
        RoomMember third = CreateThird();
        room.Admit(third);
    }

    private static RoomMember CreateThird()
    {
        return new RoomMember(ThirdAccountId, ThirdNickname);
    }

    private static WaitingRoom CreateTwoPlayerRoomWithReadyGuest()
    {
        WaitingRoom room = RoomSampleFactory.CreateTwoPlayerRoom();
        AdmitGuest(room);
        room.SetReady(GuestAccountId, isReady: true);
        return room;
    }
}
