using System;
using System.Globalization;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Matches.Walls;
using Microsoft.Xna.Framework;

namespace Bastion.Client.Screens.Matches.Scene;

public static class BoardSceneLayout
{
    private const string GoalMeshPrefix = "Meta";
    private const string TwoPlayerGoalMeshPrefix = "Meta_Fila";
    private const string FourPlayerGoalRowPrefix = "Meta4J_Fila";
    private const string FourPlayerGoalColumnPrefix = "Meta4J_Columna";
    private const char FirstColumnName = 'A';
    private const int FirstRowNumber = 1;
    private const float BoardHalves = 2f;
    public const float SurfaceHeight = 0f;
    public const float BoardCenter = 0f;
    private const float CameraHeight = 16f;
    private const float CameraDistance = 12.5f;
    private const float OppositeCameraDistance = -CameraDistance;
    private const float GrooveOffset = 0.5f;
    private const float WallLength = 1.8f;
    private const float WallThickness = 0.14f;
    private const float WallHeight = 0.45f;
    private const float WallCenterHeight = SurfaceHeight + (WallHeight * WallMesh.HalfSide);
    private const float OffBoardDistance = 1000f;
    private const float PawnHeight = 0.9f;
    private const float PawnHalfWidth = 0.17f;

    private static readonly Vector3 _surfaceCenter = new(BoardCenter, SurfaceHeight, BoardCenter);
    private static readonly Vector3 _pawnNearCorner = new(-PawnHalfWidth, SurfaceHeight, -PawnHalfWidth);
    private static readonly Vector3 _pawnFarCorner = new(PawnHalfWidth, PawnHeight, PawnHalfWidth);

    public static Plane Surface { get; } = new(_surfaceCenter, Vector3.Up);

    public static Vector3 OffBoardPoint { get; } = new(OffBoardDistance, SurfaceHeight, OffBoardDistance);

    public static Vector3 GetCellCenter(byte boardSize, BoardCoordinates coordinates)
    {
        ArgumentNullException.ThrowIfNull(coordinates);

        float centerIndex = GetCenterIndex(boardSize);
        float columnOffset = coordinates.ColumnIndex - centerIndex;
        float rowOffset = centerIndex - coordinates.RowIndex;
        return new Vector3(columnOffset, SurfaceHeight, rowOffset);
    }

    public static BoardCoordinates FindCoordinates(byte boardSize, Vector3 surfacePoint)
    {
        BoardCoordinates coordinates = ToBoardCoordinates(boardSize, surfacePoint, MathF.Round);
        if (!BoardLayout.IsInside(boardSize, coordinates))
        {
            return BoardLayout.OffBoardSquare;
        }

        return coordinates;
    }

    public static bool IsPawnHit(byte boardSize, BoardCoordinates pawnSquare, Ray cursorRay)
    {
        Vector3 center = GetCellCenter(boardSize, pawnSquare);
        var pawnBounds = new BoundingBox(center + _pawnNearCorner, center + _pawnFarCorner);
        float? hitDistance = cursorRay.Intersects(pawnBounds);
        return hitDistance is not null;
    }

    public static BoardCoordinates FindGroove(byte boardSize, Vector3 surfacePoint)
    {
        BoardCoordinates groove = ToBoardCoordinates(boardSize, surfacePoint, MathF.Floor);
        if (!WallPolicy.IsGrooveOnBoard(boardSize, groove))
        {
            return BoardLayout.OffBoardSquare;
        }

        return groove;
    }

    public static Matrix GetWallTransform(byte boardSize, Wall wall)
    {
        ArgumentNullException.ThrowIfNull(wall);

        float centerIndex = GetCenterIndex(boardSize);
        float centerX = wall.Groove.ColumnIndex + GrooveOffset - centerIndex;
        float centerZ = centerIndex - wall.Groove.RowIndex - GrooveOffset;
        bool isHorizontal = wall.Orientation == WallOrientation.Horizontal;
        float scaleX = isHorizontal ? WallLength : WallThickness;
        float scaleZ = isHorizontal ? WallThickness : WallLength;
        var scale = Matrix.CreateScale(scaleX, WallHeight, scaleZ);
        var translation = Matrix.CreateTranslation(centerX, WallCenterHeight, centerZ);
        Matrix transform = scale * translation;
        return transform;
    }

    public static Vector3 GetCameraPosition(byte ownTurnOrder)
    {
        return ownTurnOrder switch
        {
            Match.FirstTurnOrder => new Vector3(BoardCenter, CameraHeight, CameraDistance),
            Match.SecondTurnOrder => new Vector3(BoardCenter, CameraHeight, OppositeCameraDistance),
            Match.ThirdTurnOrder => new Vector3(OppositeCameraDistance, CameraHeight, BoardCenter),
            Match.FourthTurnOrder => new Vector3(CameraDistance, CameraHeight, BoardCenter),
            _ => throw new ArgumentOutOfRangeException(nameof(ownTurnOrder), ownTurnOrder, "Unsupported turn order."),
        };
    }

    public static string GetGoalMeshName(byte boardSize, byte turnOrder, int playerCount)
    {
        BoardCoordinates startingCoordinates = BoardLayout.GetStartingCoordinates(boardSize, turnOrder);
        if (playerCount == Match.TwoPlayerCount)
        {
            int goalRowNumber = boardSize - startingCoordinates.RowIndex;
            return string.Create(CultureInfo.InvariantCulture, $"{TwoPlayerGoalMeshPrefix}{goalRowNumber}");
        }

        return GetFourPlayerGoalMeshName(boardSize, startingCoordinates);
    }

    public static bool IsGoalMesh(string meshName)
    {
        ArgumentNullException.ThrowIfNull(meshName);

        return meshName.StartsWith(GoalMeshPrefix, StringComparison.Ordinal);
    }

    private static BoardCoordinates ToBoardCoordinates(
        byte boardSize,
        Vector3 surfacePoint,
        Func<float, float> snapRule)
    {
        float centerIndex = GetCenterIndex(boardSize);
        float columnPosition = surfacePoint.X + centerIndex;
        float rowPosition = centerIndex - surfacePoint.Z;
        float snappedColumn = snapRule(columnPosition);
        float snappedRow = snapRule(rowPosition);
        int columnIndex = (int)snappedColumn;
        int rowIndex = (int)snappedRow;
        var coordinates = new BoardCoordinates(columnIndex, rowIndex);
        return coordinates;
    }

    private static float GetCenterIndex(byte boardSize)
    {
        int lastIndex = BoardLayout.GetLastIndex(boardSize);
        float centerIndex = lastIndex / BoardHalves;
        return centerIndex;
    }

    private static string GetFourPlayerGoalMeshName(byte boardSize, BoardCoordinates startingCoordinates)
    {
        int lastIndex = BoardLayout.GetLastIndex(boardSize);
        if (startingCoordinates.RowIndex == BoardLayout.FirstIndex)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{FourPlayerGoalRowPrefix}{boardSize}");
        }

        if (startingCoordinates.RowIndex == lastIndex)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{FourPlayerGoalRowPrefix}{FirstRowNumber}");
        }

        int lastColumnCode = FirstColumnName + lastIndex;
        char lastColumnName = (char)lastColumnCode;
        char goalColumn = startingCoordinates.ColumnIndex == BoardLayout.FirstIndex ? lastColumnName : FirstColumnName;
        return string.Create(CultureInfo.InvariantCulture, $"{FourPlayerGoalColumnPrefix}{goalColumn}");
    }
}
