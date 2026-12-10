using Bastion.Domain.Rooms;
using Bastion.Server.Application.Rooms;

namespace Bastion.Server.Host.Tests.Fakes;

public static class FakeRooms
{
    private const int NoRoomId = 0;
    private const int NoAccountId = 0;
    private const byte NoWalls = 0;
    private const byte NoClock = 0;

    public static RoomSnapshot CreateEmpty()
    {
        var identity = new RoomIdentity(NoRoomId, string.Empty);
        var settings = new RoomSettings(FakeGameModes.CreateClassic(), NoWalls, NoClock);
        var host = new RoomMember(NoAccountId, string.Empty);
        var room = new WaitingRoom(identity, settings, host);
        return RoomSnapshot.Capture(room);
    }
}
