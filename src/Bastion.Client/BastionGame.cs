using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking;
using Bastion.Client.Platform;
using Bastion.Client.Screens;
using Bastion.Client.Screens.MainMenu;
using Bastion.Client.Screens.Matches;
using Bastion.Client.Screens.Matches.Scene;
using Bastion.Client.Screens.Matches.Walls;
using Bastion.Client.Theme;
using Bastion.Domain.Matches.Boards;
using Gum;
using Gum.Forms;
using Gum.Forms.Controls;
using Gum.Forms.Input;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using log4net;

namespace Bastion.Client;

public sealed class BastionGame : Game
{
    private const int InitialWindowWidth = 1280;
    private const int InitialWindowHeight = 720;
    private const int MinimumWindowWidth = 1024;
    private const int MinimumWindowHeight = 600;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(BastionGame));

    private readonly GraphicsDeviceManager _graphics;
    private readonly ServerConnection _serverConnection;
    private readonly BoardInputGate _boardInputGate = new(TimeProvider.System);
    private Navigator? _screenNavigator;
    private BoardScene? _boardScene;
    private EntranceScene? _entranceScene;
    private WindowPhotoDropSource? _photoDropSource;

    public BastionGame()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = InitialWindowWidth,
            PreferredBackBufferHeight = InitialWindowHeight,
        };
        _serverConnection = new ServerConnection(TimeProvider.System);
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.AllowUserResizing = true;
    }

    protected override void Initialize()
    {
        GumService.Default.Initialize(this, DefaultVisualsVersion.V3);
        GumService.Default.UseSingleThreadedAsync();
        ThemeInitializer.Initialize(this);
        var languagePreferenceStore = new LanguagePreferenceStore();
        var languages = new LanguageService(languagePreferenceStore, GumService.Default.LocalizationService);
        languages.LoadInitialLanguage();
        var clipboard = new Clipboard(GumService.Default.Clipboard);
        _photoDropSource = new WindowPhotoDropSource(Window);
        var photoPreparer = new ProfilePhotoPreparer(GraphicsDevice);
        var screenHost = new ScreenHost(GumService.Default.Root, GumService.Default.ModalRoot);
        _screenNavigator = new Navigator(
            _serverConnection,
            languages,
            clipboard,
            new SystemWebBrowser(),
            TimeProvider.System,
            _photoDropSource,
            photoPreparer,
            new SearchChoiceStore(),
            screenHost);
        _screenNavigator.GameExitRequested += HandleGameExitRequested;
        _screenNavigator.ShowLogin();
        Window.ClientSizeChanged += HandleClientSizeChanged;
        FitUiToWindow();
        base.Initialize();
    }

    protected override void LoadContent()
    {
        var sceneModels = new SceneModelCatalog(Content);
        _boardScene = new BoardScene(GraphicsDevice, sceneModels, TimeProvider.System);
        _entranceScene = new EntranceScene(GraphicsDevice, sceneModels);
        base.LoadContent();
    }

    protected override void Update(GameTime gameTime)
    {
        ArgumentNullException.ThrowIfNull(gameTime);

        GumService.Default.Update(gameTime);
        if (GumService.Default.Keyboard.KeyPushed(Keys.Escape))
        {
            _screenNavigator?.DismissTopmost();
        }

        if (GumService.Default.Keyboard.KeyPushed(Keys.Enter))
        {
            _screenNavigator?.AcceptTopmost();
        }

        ApplyBoardInput();
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        ArgumentNullException.ThrowIfNull(gameTime);

        GraphicsDevice.Clear(Palette.Background);
        DrawShownMatchBoard();
        DrawBackdropScene(gameTime);
        GumService.Default.Draw();
        base.Draw(gameTime);
    }

    protected override void OnExiting(object sender, ExitingEventArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (_screenNavigator?.ShouldHoldGameExit() == true)
        {
            args.Cancel = true;
            _screenNavigator.OpenMatchExitConfirmation();
            return;
        }

        base.OnExiting(sender, args);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Window.ClientSizeChanged -= HandleClientSizeChanged;
            UnsubscribeFromNavigator();
            _screenNavigator?.Dispose();
            _boardScene?.Dispose();
            _entranceScene?.Dispose();
            _photoDropSource?.Dispose();
            _serverConnection.Dispose();
            _graphics.Dispose();
        }

        base.Dispose(disposing);
    }

    private void UnsubscribeFromNavigator()
    {
        if (_screenNavigator is null)
        {
            return;
        }

        _screenNavigator.GameExitRequested -= HandleGameExitRequested;
    }

    private void HandleGameExitRequested(object? sender, EventArgs e)
    {
        Exit();
    }

    private void HandleClientSizeChanged(object? sender, EventArgs e)
    {
        KeepMinimumWindowSize();
        FitUiToWindow();
    }

    private void KeepMinimumWindowSize()
    {
        int width = Math.Max(Window.ClientBounds.Width, MinimumWindowWidth);
        int height = Math.Max(Window.ClientBounds.Height, MinimumWindowHeight);
        bool isSameSize = width == _graphics.PreferredBackBufferWidth && height == _graphics.PreferredBackBufferHeight;
        if (isSameSize)
        {
            return;
        }

        _graphics.PreferredBackBufferWidth = width;
        _graphics.PreferredBackBufferHeight = height;
        _graphics.ApplyChanges();
    }

    private void FitUiToWindow()
    {
        Viewport viewport = GraphicsDevice.Viewport;
        GumService.Default.CanvasWidth = viewport.Width;
        GumService.Default.CanvasHeight = viewport.Height;
        GumService.Default.Root.UpdateLayout();
    }

    private void ApplyBoardInput()
    {
        bool isDialogOpen = _screenNavigator?.HasOpenDialog == true;
        _boardInputGate.TrackDialogs(isDialogOpen);
        MatchViewModel? shownMatch = _screenNavigator?.ShownMatch;
        if (shownMatch is null || _boardScene is null || !_boardInputGate.CanReachBoard())
        {
            return;
        }

        ApplyBoardKeys(shownMatch);
        ICursor cursor = GumService.Default.Cursor;
        if (shownMatch.WallPlacement.IsActive)
        {
            ApplyWallCursor(_boardScene, shownMatch, cursor);
            return;
        }

        ApplyBoardClick(_boardScene, shownMatch, cursor);
    }

    private static void ApplyBoardKeys(MatchViewModel shownMatch)
    {
        if (InteractiveGue.CurrentInputReceiver is not null)
        {
            return;
        }

        WallPlacementViewModel wallPlacement = shownMatch.WallPlacement;
        if (GumService.Default.Keyboard.KeyPushed(Keys.R))
        {
            wallPlacement.Rotate();
        }

        if (GumService.Default.Keyboard.KeyPushed(Keys.Enter))
        {
            _ = RunSafely(wallPlacement.Confirm());
        }

        if (GumService.Default.Keyboard.KeyPushed(Keys.Escape))
        {
            wallPlacement.Cancel();
            shownMatch.MatchPlay.ClearSelection();
        }
    }

    private static async Task RunSafely(Task task)
    {
        try
        {
            await task;
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("A board action ended after the game was closed.", ex);
        }
    }

    private static void ApplyWallCursor(BoardScene boardScene, MatchViewModel shownMatch, ICursor cursor)
    {
        WallPlacementViewModel wallPlacement = shownMatch.WallPlacement;
        if (cursor.SecondaryClick)
        {
            wallPlacement.Rotate();
        }

        var cursorPosition = new Point(cursor.X, cursor.Y);
        BoardCoordinates groove = boardScene.FindGrooveUnderCursor(shownMatch, cursorPosition);
        if (IsOverGumControl(cursor) || groove == BoardLayout.OffBoardSquare)
        {
            wallPlacement.ClearHover();
            return;
        }

        wallPlacement.HoverGroove(groove);
        if (cursor.PrimaryClick)
        {
            wallPlacement.ChooseGroove(groove);
        }
    }

    private static bool IsOverGumControl(ICursor cursor)
    {
        object? controlOver = cursor.VisualOver?.FormsControlAsObject;
        return controlOver is FrameworkElement && controlOver is not ScreenView;
    }

    private static void ApplyBoardClick(BoardScene boardScene, MatchViewModel shownMatch, ICursor cursor)
    {
        if (!cursor.PrimaryClick || IsOverGumControl(cursor))
        {
            return;
        }

        var cursorPosition = new Point(cursor.X, cursor.Y);
        BoardCoordinates square = boardScene.FindSquareUnderCursor(shownMatch, cursorPosition);
        if (square == BoardLayout.OffBoardSquare)
        {
            shownMatch.MatchPlay.ClearSelection();
            return;
        }

        _ = RunSafely(shownMatch.MatchPlay.SelectSquare(square));
    }

    private void DrawBackdropScene(GameTime gameTime)
    {
        if (_entranceScene is null || _screenNavigator is null)
        {
            return;
        }

        switch (_screenNavigator.ShownBackdrop)
        {
            case SceneBackdrop.Entrance:
                _entranceScene.Draw(gameTime);
                break;
            case SceneBackdrop.MainMenu:
                _entranceScene.DrawStill();
                break;
            case SceneBackdrop.None:
                break;
            default:
                throw new InvalidOperationException("Unsupported scene backdrop.");
        }
    }

    private void DrawShownMatchBoard()
    {
        MatchViewModel? shownMatch = _screenNavigator?.ShownMatch;
        if (shownMatch is null || _boardScene is null)
        {
            return;
        }

        _boardScene.Draw(shownMatch);
    }
}
