using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Client.Screens.Matches.Walls;
using Bastion.Client.Theme;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Matches.Walls;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Bastion.Client.Screens.Matches.Scene;

public sealed class BoardScene : IDisposable
{
    private const byte ClassicBoardSize = 9;
    private const byte QuickBoardSize = 7;
    private const float FieldOfViewDegrees = 40f;
    private const float NearPlaneDistance = 1f;
    private const float FarPlaneDistance = 60f;
    private const float NearScreenDepth = 0f;
    private const float FarScreenDepth = 1f;
    private const float HighlightHalfSize = 0.4f;
    private const float HighlightHeight = 0.02f;
    private const int FirstVertex = 0;
    private const int QuadTriangleCount = 2;
    private const float SelectedPawnLightening = 0.35f;
    private const float OpaqueAlpha = 1f;
    private const float GhostAlpha = 0.55f;

    private static readonly VertexPositionColor[] _reachableVertices = CreateHighlightQuad(Palette.ReachableSquare);
    private static readonly VertexPositionColor[] _vacatedVertices = CreateHighlightQuad(Palette.VacatedSquare);

    private readonly GraphicsDevice _graphicsDevice;
    private readonly SceneModel _classicBoardModel;
    private readonly SceneModel _quickBoardModel;
    private readonly SceneModel _pawnModel;
    private readonly BasicEffect _highlightEffect;
    private readonly BasicEffect _wallEffect;
    private readonly Dictionary<string, Color> _goalColorsByMeshName = [];
    private readonly PawnGlide _pawnGlide;
    private MatchViewModel? _preparedMatch;
    private int _preparedPawnCount;

    public BoardScene(GraphicsDevice graphicsDevice, SceneModelCatalog models, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(models);

        _graphicsDevice = graphicsDevice;
        _classicBoardModel = models.ClassicBoard;
        _quickBoardModel = models.QuickBoard;
        _pawnModel = models.Pawn;
        _pawnGlide = new PawnGlide(timeProvider);
        _highlightEffect = new BasicEffect(graphicsDevice)
        {
            VertexColorEnabled = true,
        };
        _wallEffect = new BasicEffect(graphicsDevice)
        {
            PreferPerPixelLighting = true,
        };
        _wallEffect.EnableDefaultLighting();
    }

    public void Draw(MatchViewModel match)
    {
        ArgumentNullException.ThrowIfNull(match);

        ForgetPreviousMatch(match);
        PrepareGoalColors(match);
        SceneCamera camera = CreateCamera(match.OwnTurnOrder);
        ApplyDeviceStates();
        DrawBoard(GetBoardModel(match.BoardSize), camera);
        DrawHighlights(match, camera);
        DrawWalls(match, camera);
        foreach (BoardPawn pawn in match.Pawns)
        {
            DrawPawn(match, pawn, camera);
        }
    }

    public BoardCoordinates FindSquareUnderCursor(MatchViewModel match, Point cursorPosition)
    {
        ArgumentNullException.ThrowIfNull(match);

        Ray cursorRay = CreateCursorRay(match, cursorPosition);
        BoardCoordinates? ownPawn = match.MatchPlay.Pawns.GetValueOrDefault(match.OwnTurnOrder);
        if (ownPawn is not null && BoardSceneLayout.IsPawnHit(match.BoardSize, ownPawn, cursorRay))
        {
            return ownPawn;
        }

        Vector3 surfacePoint = FindSurfacePoint(cursorRay);
        return BoardSceneLayout.FindCoordinates(match.BoardSize, surfacePoint);
    }

    public BoardCoordinates FindGrooveUnderCursor(MatchViewModel match, Point cursorPosition)
    {
        ArgumentNullException.ThrowIfNull(match);

        Ray cursorRay = CreateCursorRay(match, cursorPosition);
        Vector3 surfacePoint = FindSurfacePoint(cursorRay);
        return BoardSceneLayout.FindGroove(match.BoardSize, surfacePoint);
    }

    public void Dispose()
    {
        _highlightEffect.Dispose();
        _wallEffect.Dispose();
    }

    private static VertexPositionColor[] CreateHighlightQuad(Color color)
    {
        var nearLeftCorner = new Vector3(-HighlightHalfSize, HighlightHeight, HighlightHalfSize);
        var nearRightCorner = new Vector3(HighlightHalfSize, HighlightHeight, HighlightHalfSize);
        var farLeftCorner = new Vector3(-HighlightHalfSize, HighlightHeight, -HighlightHalfSize);
        var farRightCorner = new Vector3(HighlightHalfSize, HighlightHeight, -HighlightHalfSize);
        var nearLeft = new VertexPositionColor(nearLeftCorner, color);
        var nearRight = new VertexPositionColor(nearRightCorner, color);
        var farLeft = new VertexPositionColor(farLeftCorner, color);
        var farRight = new VertexPositionColor(farRightCorner, color);
        VertexPositionColor[] quadVertices = [nearLeft, farLeft, farRight, nearLeft, farRight, nearRight];
        return quadVertices;
    }

    private void ForgetPreviousMatch(MatchViewModel match)
    {
        if (!ReferenceEquals(_preparedMatch, match))
        {
            _pawnGlide.Reset();
        }
    }

    private void PrepareGoalColors(MatchViewModel match)
    {
        if (AreGoalColorsCurrent(match))
        {
            return;
        }

        _goalColorsByMeshName.Clear();
        IEnumerable<MatchPlayerViewModel> remainingPlayers = match.Players.Where(candidate => !candidate.HasLeft);
        foreach (MatchPlayerViewModel player in remainingPlayers)
        {
            string goalMeshName = BoardSceneLayout.GetGoalMeshName(
                match.BoardSize,
                player.TurnOrder,
                match.Players.Count);
            _goalColorsByMeshName[goalMeshName] = Palette.GetPawnColor(player.PawnSymbol);
        }

        _preparedMatch = match;
        _preparedPawnCount = match.Pawns.Count;
    }

    private bool AreGoalColorsCurrent(MatchViewModel match)
    {
        return ReferenceEquals(_preparedMatch, match) && _preparedPawnCount == match.Pawns.Count;
    }

    private SceneCamera CreateCamera(byte ownTurnOrder)
    {
        Vector3 cameraPosition = BoardSceneLayout.GetCameraPosition(ownTurnOrder);
        var view = Matrix.CreateLookAt(cameraPosition, Vector3.Zero, Vector3.Up);
        float fieldOfView = MathHelper.ToRadians(FieldOfViewDegrees);
        var projection = Matrix.CreatePerspectiveFieldOfView(
            fieldOfView,
            _graphicsDevice.Viewport.AspectRatio,
            NearPlaneDistance,
            FarPlaneDistance);
        return new SceneCamera(view, projection);
    }

    private void ApplyDeviceStates()
    {
        _graphicsDevice.BlendState = BlendState.Opaque;
        _graphicsDevice.DepthStencilState = DepthStencilState.Default;
        _graphicsDevice.RasterizerState = RasterizerState.CullNone;
    }

    private SceneModel GetBoardModel(byte boardSize)
    {
        return boardSize switch
        {
            ClassicBoardSize => _classicBoardModel,
            QuickBoardSize => _quickBoardModel,
            _ => throw new ArgumentOutOfRangeException(nameof(boardSize), boardSize, "Unsupported board size."),
        };
    }

    private void DrawBoard(SceneModel boardModel, SceneCamera camera)
    {
        foreach (ModelMesh mesh in boardModel.Model.Meshes)
        {
            if (!BoardSceneLayout.IsGoalMesh(mesh.Name))
            {
                boardModel.DrawMesh(mesh, Matrix.Identity, camera);
                continue;
            }

            bool hasGoalColor = _goalColorsByMeshName.TryGetValue(mesh.Name, out Color goalColor);
            if (hasGoalColor)
            {
                SceneModel.TintMesh(mesh, goalColor);
                boardModel.DrawMesh(mesh, Matrix.Identity, camera);
            }
        }
    }

    private void DrawHighlights(MatchViewModel match, SceneCamera camera)
    {
        _graphicsDevice.BlendState = BlendState.NonPremultiplied;
        _graphicsDevice.DepthStencilState = DepthStencilState.None;
        _highlightEffect.View = camera.View;
        _highlightEffect.Projection = camera.Projection;
        if (match.MatchPlay.VacatedSquare is not null)
        {
            DrawSquareHighlight(match.BoardSize, match.MatchPlay.VacatedSquare, _vacatedVertices);
        }

        foreach (BoardCoordinates square in match.MatchPlay.ReachableSquares)
        {
            DrawSquareHighlight(match.BoardSize, square, _reachableVertices);
        }

        ApplyDeviceStates();
    }

    private void DrawSquareHighlight(byte boardSize, BoardCoordinates square, VertexPositionColor[] vertices)
    {
        Vector3 center = BoardSceneLayout.GetCellCenter(boardSize, square);
        _highlightEffect.World = Matrix.CreateTranslation(center);
        foreach (EffectPass pass in _highlightEffect.CurrentTechnique.Passes)
        {
            pass.Apply();
            _graphicsDevice.DrawUserPrimitives(
                PrimitiveType.TriangleList,
                vertices,
                FirstVertex,
                QuadTriangleCount);
        }
    }

    private void DrawWalls(MatchViewModel match, SceneCamera camera)
    {
        _wallEffect.View = camera.View;
        _wallEffect.Projection = camera.Projection;
        _wallEffect.Alpha = OpaqueAlpha;
        foreach (Wall wall in match.MatchPlay.Walls)
        {
            Color wallColor = wall == match.MatchPlay.NewestWall ? Palette.NewestWall : Palette.Wall;
            DrawWall(match.BoardSize, wall, wallColor);
        }

        WallPlacementViewModel wallPlacement = match.WallPlacement;
        if (wallPlacement.PendingWall is not null)
        {
            DrawWall(match.BoardSize, wallPlacement.PendingWall, Palette.PendingWall);
        }

        if (wallPlacement.HoveredWall is not null)
        {
            DrawWallGhost(match.BoardSize, wallPlacement.HoveredWall, wallPlacement.IsHoveredWallValid);
        }
    }

    private void DrawWallGhost(byte boardSize, Wall hoveredWall, bool isValid)
    {
        Color ghostColor = isValid ? Palette.ValidWallGhost : Palette.InvalidWallGhost;
        _graphicsDevice.BlendState = BlendState.AlphaBlend;
        _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
        _wallEffect.Alpha = GhostAlpha;
        DrawWall(boardSize, hoveredWall, ghostColor);
        _wallEffect.Alpha = OpaqueAlpha;
        ApplyDeviceStates();
    }

    private void DrawWall(byte boardSize, Wall wall, Color color)
    {
        _wallEffect.World = BoardSceneLayout.GetWallTransform(boardSize, wall);
        _wallEffect.DiffuseColor = color.ToVector3();
        WallMesh.Draw(_graphicsDevice, _wallEffect);
    }

    private void DrawPawn(MatchViewModel match, BoardPawn pawn, SceneCamera camera)
    {
        Vector3 pawnCenter = BoardSceneLayout.GetCellCenter(match.BoardSize, pawn.Coordinates);
        Vector3 pawnPosition = _pawnGlide.Locate(pawn.Symbol, pawnCenter);
        var world = Matrix.CreateTranslation(pawnPosition);
        Color pawnColor = GetPawnColor(match.MatchPlay, pawn);
        foreach (ModelMesh mesh in _pawnModel.Model.Meshes)
        {
            SceneModel.TintMesh(mesh, pawnColor);
            _pawnModel.DrawMesh(mesh, world, camera);
        }
    }

    private static Color GetPawnColor(MatchPlayViewModel matchPlayViewModel, BoardPawn pawn)
    {
        Color pawnColor = Palette.GetPawnColor(pawn.Symbol);
        if (pawn.Coordinates != matchPlayViewModel.SelectedPawn)
        {
            return pawnColor;
        }

        var selectedColor = Color.Lerp(pawnColor, Palette.White, SelectedPawnLightening);
        return selectedColor;
    }

    private static Vector3 FindSurfacePoint(Ray cursorRay)
    {
        float? surfaceDistance = cursorRay.Intersects(BoardSceneLayout.Surface);
        if (surfaceDistance is null)
        {
            return BoardSceneLayout.OffBoardPoint;
        }

        Vector3 surfaceOffset = cursorRay.Direction * surfaceDistance.Value;
        return cursorRay.Position + surfaceOffset;
    }

    private Ray CreateCursorRay(MatchViewModel match, Point cursorPosition)
    {
        SceneCamera camera = CreateCamera(match.OwnTurnOrder);
        var nearScreenPoint = new Vector3(cursorPosition.X, cursorPosition.Y, NearScreenDepth);
        var farScreenPoint = new Vector3(cursorPosition.X, cursorPosition.Y, FarScreenDepth);
        Viewport viewport = _graphicsDevice.Viewport;
        Vector3 nearPoint = viewport.Unproject(nearScreenPoint, camera.Projection, camera.View, Matrix.Identity);
        Vector3 farPoint = viewport.Unproject(farScreenPoint, camera.Projection, camera.View, Matrix.Identity);
        Vector3 cursorDirection = farPoint - nearPoint;
        var normalizedDirection = Vector3.Normalize(cursorDirection);
        return new Ray(nearPoint, normalizedDirection);
    }
}
