using Bastion.Client.Screens.Matches.Scene;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Matches.Walls;
using Microsoft.Xna.Framework;
using Xunit;

namespace Bastion.Client.Tests.Screens.Matches.Scene;

public sealed class TestBoardSceneLayout
{
    private const byte ClassicBoardSize = 9;
    private const byte QuickBoardSize = 7;
    private const int FirstIndex = 0;
    private const int ClassicLastIndex = 8;
    private const int QuickCenterIndex = 3;
    private const int ClassicCenterIndex = 4;
    private const int SeventhRowIndex = 6;
    private const float PawnHeadHeight = 0.75f;
    private const float HeightAbovePawn = 1.2f;
    private const float ClassicHalfSpan = 4f;
    private const string ClassicFirstRowGoal = "Meta_Fila1";
    private const string ClassicLastRowGoal = "Meta_Fila9";
    private const string QuickLastRowGoal = "Meta_Fila7";
    private const string FourPlayerGoal = "Meta4J_ColumnaA";
    private const string FirstCell = "Casilla_a1";
    private const int FourPlayers = 4;

    private static readonly BoardCoordinates _firstGroove = new(FirstIndex, FirstIndex);

    [Fact]
    public void GetCellCenter_FirstCell_SitsAtNearLeftCorner()
    {
        var expectedCenter = new Vector3(-ClassicHalfSpan, BoardSceneLayout.SurfaceHeight, ClassicHalfSpan);
        var firstCell = new BoardCoordinates(FirstIndex, FirstIndex);

        Vector3 center = BoardSceneLayout.GetCellCenter(ClassicBoardSize, firstCell);

        Assert.Equal(expectedCenter, center);
    }

    [Fact]
    public void GetCellCenter_LastCell_SitsAtFarRightCorner()
    {
        var expectedCenter = new Vector3(ClassicHalfSpan, BoardSceneLayout.SurfaceHeight, -ClassicHalfSpan);
        var lastCell = new BoardCoordinates(ClassicLastIndex, ClassicLastIndex);

        Vector3 center = BoardSceneLayout.GetCellCenter(ClassicBoardSize, lastCell);

        Assert.Equal(expectedCenter, center);
    }

    [Fact]
    public void GetCellCenter_QuickBoardCenterCell_SitsAtOrigin()
    {
        var centerCell = new BoardCoordinates(QuickCenterIndex, QuickCenterIndex);

        Vector3 center = BoardSceneLayout.GetCellCenter(QuickBoardSize, centerCell);

        Assert.Equal(Vector3.Zero, center);
    }

    [Fact]
    public void FindCoordinates_FirstCellCenter_ReturnsFirstCell()
    {
        var firstCell = new BoardCoordinates(FirstIndex, FirstIndex);
        Vector3 center = BoardSceneLayout.GetCellCenter(ClassicBoardSize, firstCell);

        BoardCoordinates coordinates = BoardSceneLayout.FindCoordinates(ClassicBoardSize, center);

        Assert.Equal(firstCell, coordinates);
    }

    [Theory]
    [InlineData(FirstIndex)]
    [InlineData(ClassicLastIndex)]
    public void IsPawnHit_RayThroughTheHead_ReturnsTrue(int rowIndex)
    {
        var pawnSquare = new BoardCoordinates(ClassicCenterIndex, rowIndex);
        Ray headRay = CreateRayThroughPawn(pawnSquare, PawnHeadHeight);

        bool isHit = BoardSceneLayout.IsPawnHit(ClassicBoardSize, pawnSquare, headRay);

        Assert.True(isHit);
    }

    [Fact]
    public void FindCoordinates_RayThroughTheHead_FindsTheSquareBehind()
    {
        var pawnSquare = new BoardCoordinates(ClassicCenterIndex, SeventhRowIndex);
        var squareBehind = new BoardCoordinates(ClassicCenterIndex, SeventhRowIndex + 1);
        Ray headRay = CreateRayThroughPawn(pawnSquare, PawnHeadHeight);
        float surfaceDistance = headRay.Intersects(BoardSceneLayout.Surface).GetValueOrDefault();
        Vector3 surfaceOffset = headRay.Direction * surfaceDistance;

        BoardCoordinates square = BoardSceneLayout.FindCoordinates(ClassicBoardSize, headRay.Position + surfaceOffset);

        Assert.Equal(squareBehind, square);
    }

    [Fact]
    public void IsPawnHit_RayAboveTheHead_ReturnsFalse()
    {
        var pawnSquare = new BoardCoordinates(ClassicCenterIndex, SeventhRowIndex);
        Ray overHeadRay = CreateRayThroughPawn(pawnSquare, HeightAbovePawn);

        bool isHit = BoardSceneLayout.IsPawnHit(ClassicBoardSize, pawnSquare, overHeadRay);

        Assert.False(isHit);
    }

    [Fact]
    public void IsPawnHit_RayToTheNextColumn_ReturnsFalse()
    {
        var pawnSquare = new BoardCoordinates(ClassicCenterIndex, SeventhRowIndex);
        var nextSquare = new BoardCoordinates(ClassicCenterIndex + 1, SeventhRowIndex);
        Ray nextColumnRay = CreateRayThroughPawn(nextSquare, PawnHeadHeight);

        bool isHit = BoardSceneLayout.IsPawnHit(ClassicBoardSize, pawnSquare, nextColumnRay);

        Assert.False(isHit);
    }

    [Fact]
    public void FindCoordinates_OffBoardPoint_ReturnsOffBoardSquare()
    {
        Vector3 offBoardPoint = BoardSceneLayout.OffBoardPoint;

        BoardCoordinates coordinates = BoardSceneLayout.FindCoordinates(ClassicBoardSize, offBoardPoint);

        Assert.Equal(BoardLayout.OffBoardSquare, coordinates);
    }

    [Fact]
    public void FindGroove_OffBoardPoint_ReturnsOffBoardSquare()
    {
        Vector3 offBoardPoint = BoardSceneLayout.OffBoardPoint;

        BoardCoordinates groove = BoardSceneLayout.FindGroove(ClassicBoardSize, offBoardPoint);

        Assert.Equal(BoardLayout.OffBoardSquare, groove);
    }

    [Fact]
    public void GetWallTransform_HorizontalWall_IsLongerAlongTheRow()
    {
        var wall = new Wall(_firstGroove, WallOrientation.Horizontal);

        Matrix transform = BoardSceneLayout.GetWallTransform(ClassicBoardSize, wall);

        Assert.True(transform.M11 > transform.M33);
    }

    [Fact]
    public void GetWallTransform_VerticalWall_IsLongerAlongTheColumn()
    {
        var wall = new Wall(_firstGroove, WallOrientation.Vertical);

        Matrix transform = BoardSceneLayout.GetWallTransform(ClassicBoardSize, wall);

        Assert.True(transform.M33 > transform.M11);
    }

    [Fact]
    public void GetCameraPosition_FirstTurnOrder_LooksFromFirstRowSide()
    {
        Vector3 cameraPosition = BoardSceneLayout.GetCameraPosition(Match.FirstTurnOrder);

        bool isOnFirstRowSide = cameraPosition.Z > BoardSceneLayout.BoardCenter;
        Assert.True(isOnFirstRowSide);
    }

    [Fact]
    public void GetCameraPosition_SecondTurnOrder_LooksFromLastRowSide()
    {
        Vector3 cameraPosition = BoardSceneLayout.GetCameraPosition(Match.SecondTurnOrder);

        bool isOnLastRowSide = cameraPosition.Z < BoardSceneLayout.BoardCenter;
        Assert.True(isOnLastRowSide);
    }

    [Fact]
    public void GetCameraPosition_ThirdTurnOrder_LooksFromFirstColumnSide()
    {
        Vector3 cameraPosition = BoardSceneLayout.GetCameraPosition(Match.ThirdTurnOrder);

        bool isOnFirstColumnSide = cameraPosition.X < BoardSceneLayout.BoardCenter;
        Assert.True(isOnFirstColumnSide);
    }

    [Fact]
    public void GetCameraPosition_FourthTurnOrder_LooksFromLastColumnSide()
    {
        Vector3 cameraPosition = BoardSceneLayout.GetCameraPosition(Match.FourthTurnOrder);

        bool isOnLastColumnSide = cameraPosition.X > BoardSceneLayout.BoardCenter;
        Assert.True(isOnLastColumnSide);
    }

    [Fact]
    public void GetGoalMeshName_FirstTurnOrder_ReturnsLastRowGoal()
    {
        string goalMeshName = BoardSceneLayout.GetGoalMeshName(
            ClassicBoardSize,
            Match.FirstTurnOrder,
            Match.TwoPlayerCount);

        Assert.Equal(ClassicLastRowGoal, goalMeshName);
    }

    [Fact]
    public void GetGoalMeshName_SecondTurnOrder_ReturnsFirstRowGoal()
    {
        string goalMeshName = BoardSceneLayout.GetGoalMeshName(
            ClassicBoardSize,
            Match.SecondTurnOrder,
            Match.TwoPlayerCount);

        Assert.Equal(ClassicFirstRowGoal, goalMeshName);
    }

    [Fact]
    public void GetGoalMeshName_QuickBoardFirstTurnOrder_ReturnsLastRowGoal()
    {
        string goalMeshName = BoardSceneLayout.GetGoalMeshName(
            QuickBoardSize,
            Match.FirstTurnOrder,
            Match.TwoPlayerCount);

        Assert.Equal(QuickLastRowGoal, goalMeshName);
    }

    [Theory]
    [InlineData(Match.FirstTurnOrder, "Meta4J_Fila9")]
    [InlineData(Match.SecondTurnOrder, "Meta4J_Fila1")]
    [InlineData(Match.ThirdTurnOrder, "Meta4J_ColumnaI")]
    [InlineData(Match.FourthTurnOrder, "Meta4J_ColumnaA")]
    public void GetGoalMeshName_FourPlayers_ReturnsOppositeSideGoal(byte turnOrder, string expectedGoal)
    {
        string goalMeshName = BoardSceneLayout.GetGoalMeshName(ClassicBoardSize, turnOrder, FourPlayers);

        Assert.Equal(expectedGoal, goalMeshName);
    }

    [Fact]
    public void IsGoalMesh_FourPlayerGoal_ReturnsTrue()
    {
        bool isGoalMesh = BoardSceneLayout.IsGoalMesh(FourPlayerGoal);

        Assert.True(isGoalMesh);
    }

    [Fact]
    public void IsGoalMesh_Cell_ReturnsFalse()
    {
        bool isGoalMesh = BoardSceneLayout.IsGoalMesh(FirstCell);

        Assert.False(isGoalMesh);
    }

    private static Ray CreateRayThroughPawn(BoardCoordinates square, float height)
    {
        Vector3 cameraPosition = BoardSceneLayout.GetCameraPosition(Match.FirstTurnOrder);
        Vector3 pawnHeight = Vector3.Up * height;
        Vector3 aimedPoint = BoardSceneLayout.GetCellCenter(ClassicBoardSize, square) + pawnHeight;
        Vector3 direction = aimedPoint - cameraPosition;
        var normalizedDirection = Vector3.Normalize(direction);
        return new Ray(cameraPosition, normalizedDirection);
    }
}
