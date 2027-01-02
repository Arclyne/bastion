using System;
using Bastion.Contracts.Rooms;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Host.Rooms;
using Bastion.Server.Host.Tests.Fakes;
using Xunit;

namespace Bastion.Server.Host.Tests.Rooms;

public sealed class TestRoomTranslator
{
    private const int RoomId = 3;
    private const string Code = "K7MTQ3";
    private const int HostAccountId = 7;
    private const string HostNickname = "marta_muros";
    private const byte RoomWalls = 10;
    private const byte FiveMinuteClock = 5;

    private static readonly DateTime _now = new(2027, 1, 1, 18, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ToState_MemberAway_SaysTheyAreAway()
    {
        WaitingRoom room = CreateRoom();
        room.MarkDisconnected(HostAccountId, _now);

        RoomState state = RoomTranslator.ToState(RoomSnapshot.Capture(room), _now);

        Assert.True(Assert.Single(state.Members ?? []).IsAway);
    }

    [Fact]
    public void ToState_RoomThatChanged_KeepsTheVersion()
    {
        WaitingRoom room = CreateRoom();
        room.MarkDisconnected(HostAccountId, _now);

        RoomState state = RoomTranslator.ToState(RoomSnapshot.Capture(room), _now);

        Assert.Equal(room.Version, state.Version);
    }

    private static WaitingRoom CreateRoom()
    {
        var identity = new RoomIdentity(RoomId, Code);
        var settings = new RoomSettings(FakeGameModes.CreateFourPlayers(), RoomWalls, FiveMinuteClock);
        var host = new RoomMember(HostAccountId, HostNickname);
        return new WaitingRoom(identity, settings, host);
    }
}
