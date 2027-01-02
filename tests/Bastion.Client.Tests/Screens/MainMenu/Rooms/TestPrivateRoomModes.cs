using Bastion.Client.Networking.Rooms;
using Bastion.Client.Screens.MainMenu.Rooms;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Rooms;

public sealed class TestPrivateRoomModes
{
    [Theory]
    [InlineData(PrivateRoomGameMode.Classic, 9)]
    [InlineData(PrivateRoomGameMode.FourPlayers, 9)]
    [InlineData(PrivateRoomGameMode.Quick, 7)]
    public void GetBoardSize_EachMode_ReturnsTheSizeOfItsBoard(PrivateRoomGameMode mode, int expectedSize)
    {
        int boardSize = PrivateRoomModes.GetBoardSize(mode);

        Assert.Equal(expectedSize, boardSize);
    }
}
