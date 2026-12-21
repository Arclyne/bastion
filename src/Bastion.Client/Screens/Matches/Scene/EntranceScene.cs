using System;
using Bastion.Client.Theme;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Matches.Walls;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Bastion.Client.Screens.Matches.Scene;

public sealed class EntranceScene : IDisposable
{
    private const byte BoardSize = 9;
    private const float FieldOfViewDegrees = 34f;
    private const float NearPlaneDistance = 1f;
    private const float FarPlaneDistance = 80f;
    private const float ScreenShiftRight = 0.42f;
    private const float CameraDistance = 19f;
    private const float CameraHeight = 13.5f;
    private const float CameraYawDegrees = -28f;
    private const float CameraSwayDegrees = 4f;
    private const float CameraSwaySpeed = 0.11f;
    private const float CameraRiseHeight = 0.6f;
    private const float CameraRiseSpeed = 0.07f;
    private const float BobHeight = 0.28f;
    private const float BobSpeed = 0.9f;
    private const float SpinSpeed = 0.25f;
    private const float WallLength = 1.8f;
    private const float WallHeight = 0.45f;
    private const float WallThickness = 0.14f;
    private const float StillCameraDistance = 10.1f;
    private const float StillCameraHeight = 14f;
    private const float StillTargetDepth = 0.25f;

    private static readonly Wall[] _boardWalls =
    [
        new(new BoardCoordinates(4, 6), WallOrientation.Vertical),
        new(new BoardCoordinates(5, 5), WallOrientation.Vertical),
        new(new BoardCoordinates(6, 5), WallOrientation.Horizontal),
        new(new BoardCoordinates(4, 3), WallOrientation.Horizontal),
        new(new BoardCoordinates(6, 3), WallOrientation.Vertical),
    ];

    private static readonly FloatingPiece[] _floatingWalls =
    [
        new(new Vector3(6f, 2f, -7f), new Vector3(0.3f, 1f, 0.2f), 0f),
        new(new Vector3(-2f, 2.5f, -9.5f), new Vector3(1f, 0.4f, 0f), 1.7f),
        new(new Vector3(9.5f, -2f, -2f), new Vector3(0.2f, 1f, 0.6f), 3.1f),
        new(new Vector3(4f, -4f, 6f), new Vector3(0.7f, 0.3f, 1f), 4.4f),
        new(new Vector3(-6.5f, 1f, -7f), new Vector3(1f, 1f, 0f), 5.2f),
    ];

    private static readonly FloatingPiece[] _floatingPawns =
    [
        new(new Vector3(8.5f, 1.5f, -5f), new Vector3(0.4f, 0f, 1f), 0.8f),
        new(new Vector3(-4f, 1.5f, -11f), new Vector3(1f, 0f, 0.3f), 2.5f),
        new(new Vector3(10f, -1.5f, 3f), new Vector3(0f, 0.2f, 1f), 3.9f),
        new(new Vector3(1f, -4.5f, 7.5f), new Vector3(1f, 0f, 1f), 5.6f),
    ];

    private static readonly PawnSymbol[] _pawnSymbols =
        [PawnSymbol.Red, PawnSymbol.Green, PawnSymbol.Blue, PawnSymbol.Yellow];

    private static readonly BoardCoordinates _redPawnSquare = new(4, 1);
    private static readonly BoardCoordinates _greenPawnSquare = new(3, 7);

    private readonly GraphicsDevice _graphicsDevice;
    private readonly SceneModel _boardModel;
    private readonly SceneModel _pawnModel;
    private readonly BasicEffect _wallEffect;

    public EntranceScene(GraphicsDevice graphicsDevice, SceneModelCatalog models)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(models);

        _graphicsDevice = graphicsDevice;
        _boardModel = models.ClassicBoard;
        _pawnModel = models.Pawn;
        _wallEffect = new BasicEffect(graphicsDevice)
        {
            PreferPerPixelLighting = true,
        };
        _wallEffect.EnableDefaultLighting();
    }

    public void Draw(GameTime gameTime)
    {
        ArgumentNullException.ThrowIfNull(gameTime);

        float seconds = (float)gameTime.TotalGameTime.TotalSeconds;
        SceneCamera camera = CreateCamera(seconds);
        DrawBoardState(camera);
        DrawFloatingPieces(seconds, camera);
    }

    public void DrawStill()
    {
        var cameraPosition = new Vector3(0f, StillCameraHeight, StillCameraDistance);
        var cameraTarget = new Vector3(0f, 0f, StillTargetDepth);
        var view = Matrix.CreateLookAt(cameraPosition, cameraTarget, Vector3.Up);
        DrawBoardState(new SceneCamera(view, CreatePerspective()));
    }

    public void Dispose()
    {
        _wallEffect.Dispose();
    }

    private static Matrix CreateFloatingWorld(FloatingPiece piece, float seconds)
    {
        float bob = MathF.Sin((seconds * BobSpeed) + piece.Phase) * BobHeight;
        float spin = (seconds * SpinSpeed) + piece.Phase;
        var spinAxis = Vector3.Normalize(piece.SpinAxis);
        var rotation = Matrix.CreateFromAxisAngle(spinAxis, spin);
        var translation = Matrix.CreateTranslation(piece.Position + (Vector3.Up * bob));
        return rotation * translation;
    }

    private SceneCamera CreateCamera(float seconds)
    {
        float sway = MathF.Sin(seconds * CameraSwaySpeed) * CameraSwayDegrees;
        float yaw = MathHelper.ToRadians(CameraYawDegrees + sway);
        float rise = MathF.Sin(seconds * CameraRiseSpeed) * CameraRiseHeight;
        var cameraPosition = new Vector3(
            MathF.Sin(yaw) * CameraDistance,
            CameraHeight + rise,
            MathF.Cos(yaw) * CameraDistance);
        var view = Matrix.CreateLookAt(cameraPosition, Vector3.Zero, Vector3.Up);
        var shift = Matrix.CreateTranslation(ScreenShiftRight, 0f, 0f);
        return new SceneCamera(view, CreatePerspective() * shift);
    }

    private Matrix CreatePerspective()
    {
        return Matrix.CreatePerspectiveFieldOfView(
            MathHelper.ToRadians(FieldOfViewDegrees),
            _graphicsDevice.Viewport.AspectRatio,
            NearPlaneDistance,
            FarPlaneDistance);
    }

    private void DrawBoardState(SceneCamera camera)
    {
        _graphicsDevice.BlendState = BlendState.Opaque;
        _graphicsDevice.DepthStencilState = DepthStencilState.Default;
        _graphicsDevice.RasterizerState = RasterizerState.CullNone;
        DrawBoard(camera);
        DrawPawn(Matrix.CreateTranslation(BoardSceneLayout.GetCellCenter(BoardSize, _redPawnSquare)), PawnSymbol.Red, camera);
        DrawPawn(Matrix.CreateTranslation(BoardSceneLayout.GetCellCenter(BoardSize, _greenPawnSquare)), PawnSymbol.Green, camera);
        DrawBoardWalls(camera);
    }

    private void DrawBoard(SceneCamera camera)
    {
        foreach (ModelMesh mesh in _boardModel.Model.Meshes)
        {
            if (BoardSceneLayout.IsGoalMesh(mesh.Name))
            {
                continue;
            }

            _boardModel.DrawMesh(mesh, Matrix.Identity, camera);
        }
    }

    private void DrawPawn(Matrix world, PawnSymbol symbol, SceneCamera camera)
    {
        Color pawnColor = Palette.GetPawnColor(symbol);
        foreach (ModelMesh mesh in _pawnModel.Model.Meshes)
        {
            SceneModel.TintMesh(mesh, pawnColor);
            _pawnModel.DrawMesh(mesh, world, camera);
        }
    }

    private void DrawBoardWalls(SceneCamera camera)
    {
        PrepareWallEffect(camera);
        foreach (Wall wall in _boardWalls)
        {
            _wallEffect.World = BoardSceneLayout.GetWallTransform(BoardSize, wall);
            WallMesh.Draw(_graphicsDevice, _wallEffect);
        }
    }

    private void PrepareWallEffect(SceneCamera camera)
    {
        _wallEffect.View = camera.View;
        _wallEffect.Projection = camera.Projection;
        _wallEffect.DiffuseColor = Palette.Wall.ToVector3();
    }

    private void DrawFloatingPieces(float seconds, SceneCamera camera)
    {
        PrepareWallEffect(camera);
        var wallScale = Matrix.CreateScale(WallLength, WallHeight, WallThickness);
        foreach (FloatingPiece piece in _floatingWalls)
        {
            _wallEffect.World = wallScale * CreateFloatingWorld(piece, seconds);
            WallMesh.Draw(_graphicsDevice, _wallEffect);
        }

        for (int pawnIndex = 0; pawnIndex < _floatingPawns.Length; pawnIndex++)
        {
            Matrix world = CreateFloatingWorld(_floatingPawns[pawnIndex], seconds);
            PawnSymbol symbol = _pawnSymbols[pawnIndex % _pawnSymbols.Length];
            DrawPawn(world, symbol, camera);
        }
    }
}
