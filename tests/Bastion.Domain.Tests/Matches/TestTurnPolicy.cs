using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Matches.Moves;
using Bastion.Domain.Matches.Walls;
using Bastion.Domain.Tests.GameModes;
using Xunit;

namespace Bastion.Domain.Tests.Matches;

public sealed class TestTurnPolicy
{
    private const int GroovesPerLine = GameModeSampleFactory.ClassicBoardSize - 1;
    private const int CenterColumnIndex = 4;
    private const int FirstRowIndex = 0;

    private static readonly BoardCoordinates _firstStart = new(CenterColumnIndex, FirstRowIndex);

    [Fact]
    public void CanPlay_BlockedPawnAndNoRoomForAWall_ReturnsFalse()
    {
        Participation participation = CreateParticipationWithWalls();
        Board board = CreateBoard(FillEveryGroove());

        bool canPlay = TurnPolicy.CanPlay(board, participation);

        Assert.False(canPlay);
    }

    private static Participation CreateParticipationWithWalls()
    {
        Match match = BlockedPawnMatchFactory.CreateBeforeLastPawnMove(BlockedPawnMatchFactory.TwoWalls);
        return match.GetParticipation(BlockedPawnMatchFactory.FirstAccountId);
    }

    private static Wall[] FillEveryGroove()
    {
        IEnumerable<BoardCoordinates> grooves = Enumerable
            .Range(FirstRowIndex, GroovesPerLine * GroovesPerLine)
            .Select(ToGroove);
        return [.. grooves.SelectMany(CreateBothWalls)];
    }

    private static BoardCoordinates ToGroove(int grooveIndex)
    {
        return new BoardCoordinates(grooveIndex % GroovesPerLine, grooveIndex / GroovesPerLine);
    }

    private static Wall[] CreateBothWalls(BoardCoordinates groove)
    {
        return [new Wall(groove, WallOrientation.Horizontal), new Wall(groove, WallOrientation.Vertical)];
    }

    private static Board CreateBoard(Wall[] walls)
    {
        var pawnsByTurnOrder = new Dictionary<byte, BoardCoordinates>
        {
            [Match.FirstTurnOrder] = _firstStart,
        };
        return new Board(GameModeSampleFactory.ClassicBoardSize, pawnsByTurnOrder, walls);
    }
}
