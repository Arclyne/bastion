using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Screens.Matches.Abandonment;
using Bastion.Client.Screens.Matches.Closure;
using Bastion.Client.Screens.Matches.Connection;
using Bastion.Client.Screens.Matches.Draws;
using Bastion.Client.Screens.Matches.Walls;
using Bastion.Client.Screens.Reports;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using log4net;

namespace Bastion.Client.Screens.Matches;

public sealed class MatchView : ScreenView, IDismissibleScreen, IAcceptingScreen
{
    private const float TurnPillPaddingX = 24;
    private const int HorizontalSideCount = 2;
    private const float AbandonButtonWidth = 210;
    private const float DrawButtonWidth = 260;
    private const float BottomButtonSpacing = 10;
    private const float AbandonStatusGap = 8;

    private const float AbandonStatusOffsetY = -(ScreenMetrics.MarginY + ScreenMetrics.MenuPillHeight
        + AbandonStatusGap);

    private const float PlayerLeftNoticeWidth = 420;
    private const float MoveNoticeGap = 10;

    private const float MoveNoticeOffsetX = ScreenMetrics.MarginX + AbandonButtonWidth + BottomButtonSpacing
        + DrawButtonWidth + MoveNoticeGap;

    private const float MoveNoticeTakenWidth = MoveNoticeOffsetX + MoveNoticeGap + MatchChatPanel.PanelWidth
        + ScreenMetrics.MarginX;

    private const float WallControlsGap = 8;

    private const float WallControlsOffsetY = -(ScreenMetrics.MarginY + ScreenMetrics.MenuPillHeight
        + WallControlsGap);

    private const float ConnectionStackWidth = 560;
    private const float ConnectionStackSpacing = 10;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchView));

    private readonly MatchAbandonmentViewModel _abandonmentViewModel;
    private readonly MatchConnectionViewModel _connectionViewModel;
    private readonly MatchEndViewModel _matchEndViewModel;
    private readonly ReportDialogViewModel _reportDialog;

    public MatchView(MatchViewModel matchViewModel, JoinedMatchViewModelSet joinedMatchViewModels)
    {
        ArgumentNullException.ThrowIfNull(matchViewModel);
        ArgumentNullException.ThrowIfNull(joinedMatchViewModels);

        MatchChatViewModel chatViewModel = joinedMatchViewModels.Chat;
        _connectionViewModel = joinedMatchViewModels.Connection;
        _matchEndViewModel = matchViewModel.MatchEnd;
        _abandonmentViewModel = joinedMatchViewModels.Abandonment;
        _reportDialog = joinedMatchViewModels.ReportDialog;
        MatchPlayersPanel matchPlayersPanel = CreatePlayersPanel(matchViewModel, _reportDialog);
        Panel turnPillPanel = CreateTurnPill(matchViewModel);
        Label moveNoticeLabel = CreateMoveNotice(matchViewModel.MatchPlay);
        WallControlsPanel wallControlsPanel = CreateWallControls(matchViewModel.WallPlacement);
        MatchChatPanel matchChatPanel = CreateChatPanel(chatViewModel);
        Button abandonButton = CreateAbandonButton();
        Label abandonStatusLabel = CreateAbandonStatus();
        Label playerLeftNoticeLabel = CreatePlayerLeftNotice();
        MatchDrawViewModel drawViewModel = joinedMatchViewModels.Draw;
        StackPanel connectionStackPanel = CreateConnectionStack(_connectionViewModel, drawViewModel);
        Button drawButton = CreateDrawButton(drawViewModel);
        var lostConnectionOverlay = new LostConnectionOverlay(_connectionViewModel);
        AddChild(matchPlayersPanel);
        AddChild(turnPillPanel);
        AddChild(moveNoticeLabel);
        AddChild(wallControlsPanel);
        AddChild(matchChatPanel);
        AddChild(abandonButton);
        AddChild(drawButton);
        AddChild(abandonStatusLabel);
        AddChild(playerLeftNoticeLabel);
        AddChild(connectionStackPanel);
        AddChild(lostConnectionOverlay);
        var abandonConfirmDialogView = new AbandonConfirmDialogView(_abandonmentViewModel);
        AddFieldlessDialog(
            abandonConfirmDialogView,
            _abandonmentViewModel,
            nameof(MatchAbandonmentViewModel.IsConfirming));
        var matchEndDialogView = new MatchEndDialogView(_matchEndViewModel);
        AddFieldlessDialog(matchEndDialogView, _matchEndViewModel, nameof(MatchEndViewModel.IsShown));
        var takenOverDialogView = new MatchTakenOverDialogView(_connectionViewModel);
        AddFieldlessDialog(takenOverDialogView, _connectionViewModel, nameof(MatchConnectionViewModel.IsTakenOver));
        var reportDialogView = new ReportDialogView(_reportDialog);
        AddDialog(reportDialogView, _reportDialog, nameof(ReportDialogViewModel.IsOpen));
    }

    public void DismissTopmost()
    {
        if (_reportDialog.IsOpen)
        {
            _reportDialog.Close();
            return;
        }

        _abandonmentViewModel.CancelConfirmation();
    }

    public Task AcceptTopmost()
    {
        if (_connectionViewModel.IsTakenOver)
        {
            _connectionViewModel.GoToMenu();
        }
        else if (!_reportDialog.IsOpen)
        {
            _abandonmentViewModel.CancelConfirmation();
        }

        return Task.CompletedTask;
    }

    private static MatchPlayersPanel CreatePlayersPanel(
        MatchViewModel matchViewModel,
        ReportDialogViewModel reportDialog)
    {
        var matchPlayersPanel = new MatchPlayersPanel(matchViewModel, reportDialog);
        matchPlayersPanel.Anchor(Gum.Wireframe.Anchor.TopLeft);
        matchPlayersPanel.X = ScreenMetrics.MarginX;
        matchPlayersPanel.Y = ScreenMetrics.MarginY;
        return matchPlayersPanel;
    }

    private static Panel CreateTurnPill(MatchViewModel matchViewModel)
    {
        var pillPanel = new Panel
        {
            Width = TurnPillPaddingX * HorizontalSideCount,
            WidthUnits = DimensionUnitType.RelativeToChildren,
            Height = ScreenMetrics.MenuPillHeight,
            HeightUnits = DimensionUnitType.Absolute,
        };
        pillPanel.Anchor(Gum.Wireframe.Anchor.TopRight);
        pillPanel.X = -ScreenMetrics.MarginX;
        pillPanel.Y = ScreenMetrics.MarginY;
        Label turnLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(MatchViewModel.TurnText),
            TextStyleCatalog.IdentityName);
        turnLabel.BindingContext = matchViewModel;
        turnLabel.X = TurnPillPaddingX;
        ViewFactory.CenterVertically(turnLabel);
        pillPanel.AddChild(turnLabel);
        CardSkin.Apply(pillPanel.Visual);
        return pillPanel;
    }

    private static Label CreateMoveNotice(MatchPlayViewModel playViewModel)
    {
        Label noticeLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(MatchPlayViewModel.NoticeText),
            TextStyleCatalog.FieldError,
            -MoveNoticeTakenWidth);
        noticeLabel.WidthUnits = DimensionUnitType.RelativeToParent;
        noticeLabel.BindingContext = playViewModel;
        noticeLabel.SetBinding(nameof(IsVisible), nameof(MatchPlayViewModel.HasNotice));
        noticeLabel.Anchor(Gum.Wireframe.Anchor.BottomLeft);
        noticeLabel.X = MoveNoticeOffsetX;
        noticeLabel.Y = -ScreenMetrics.MarginY;
        return noticeLabel;
    }

    private static WallControlsPanel CreateWallControls(WallPlacementViewModel wallPlacement)
    {
        var wallControlsPanel = new WallControlsPanel(wallPlacement);
        wallControlsPanel.Anchor(Gum.Wireframe.Anchor.Bottom);
        wallControlsPanel.Y = WallControlsOffsetY;
        return wallControlsPanel;
    }

    private static MatchChatPanel CreateChatPanel(MatchChatViewModel chatViewModel)
    {
        var matchChatPanel = new MatchChatPanel(chatViewModel);
        matchChatPanel.Anchor(Gum.Wireframe.Anchor.BottomRight);
        matchChatPanel.X = -ScreenMetrics.MarginX;
        matchChatPanel.Y = -ScreenMetrics.MarginY;
        return matchChatPanel;
    }

    private Button CreateAbandonButton()
    {
        Button button = ViewFactory.CreateButton(
            nameof(Strings.MatchAbandonButton),
            AbandonButtonWidth,
            ScreenMetrics.MenuPillHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Pill);
        button.BindingContext = _abandonmentViewModel;
        button.SetBinding(nameof(IsEnabled), nameof(MatchAbandonmentViewModel.CanAbandon));
        button.Anchor(Gum.Wireframe.Anchor.BottomLeft);
        button.X = ScreenMetrics.MarginX;
        button.Y = -ScreenMetrics.MarginY;
        button.Click += HandleAbandonClick;
        return button;
    }

    private async void HandleAbandonClick(object? sender, EventArgs e)
    {
        try
        {
            await _abandonmentViewModel.OpenConfirmation();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The match could not be left because the connection is closed.", ex);
        }
    }

    private Label CreateAbandonStatus()
    {
        Label statusLabel = ViewFactory.CreateBoundNotice(
            nameof(MatchAbandonmentViewModel.StatusText),
            nameof(MatchAbandonmentViewModel.HasStatus),
            TextStyleCatalog.FieldError);
        ViewFactory.SetFixedWidth(statusLabel, AbandonButtonWidth);
        statusLabel.BindingContext = _abandonmentViewModel;
        statusLabel.Anchor(Gum.Wireframe.Anchor.BottomLeft);
        statusLabel.X = ScreenMetrics.MarginX;
        statusLabel.Y = AbandonStatusOffsetY;
        return statusLabel;
    }

    private Label CreatePlayerLeftNotice()
    {
        Label noticeLabel = ViewFactory.CreateBoundNotice(
            nameof(MatchAbandonmentViewModel.PlayerLeftText),
            nameof(MatchAbandonmentViewModel.HasPlayerLeft),
            TextStyleCatalog.IdentityName);
        ViewFactory.SetFixedWidth(noticeLabel, PlayerLeftNoticeWidth);
        noticeLabel.BindingContext = _abandonmentViewModel;
        noticeLabel.Anchor(Gum.Wireframe.Anchor.Top);
        noticeLabel.Y = ScreenMetrics.MarginY;
        return noticeLabel;
    }

    private static StackPanel CreateConnectionStack(
        MatchConnectionViewModel connectionViewModel,
        MatchDrawViewModel drawViewModel)
    {
        var connectionStackPanel = new StackPanel
        {
            Width = ConnectionStackWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Spacing = ConnectionStackSpacing,
        };
        connectionStackPanel.Anchor(Gum.Wireframe.Anchor.Top);
        connectionStackPanel.Y = ScreenMetrics.MarginY;
        var connectionToast = new ConnectionToast(connectionViewModel);
        var rivalAwayCard = new RivalAwayCard(connectionViewModel);
        var drawToast = new DrawToast(drawViewModel);
        var drawOfferCard = new DrawOfferCard(drawViewModel);
        ViewFactory.CenterHorizontally(connectionToast);
        ViewFactory.CenterHorizontally(rivalAwayCard);
        ViewFactory.CenterHorizontally(drawToast);
        ViewFactory.CenterHorizontally(drawOfferCard);
        connectionStackPanel.AddChild(connectionToast);
        connectionStackPanel.AddChild(drawToast);
        connectionStackPanel.AddChild(rivalAwayCard);
        connectionStackPanel.AddChild(drawOfferCard);
        return connectionStackPanel;
    }

    private static Button CreateDrawButton(MatchDrawViewModel drawViewModel)
    {
        Button button = ViewFactory.CreateBoundUntranslatedButton(
            nameof(MatchDrawViewModel.OfferButtonText),
            DrawButtonWidth,
            ScreenMetrics.MenuPillHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Pill);
        button.BindingContext = drawViewModel;
        button.SetBinding(nameof(IsVisible), nameof(MatchDrawViewModel.IsOfferButtonShown));
        button.SetBinding(nameof(IsEnabled), nameof(MatchDrawViewModel.CanOfferDraw));
        button.Anchor(Gum.Wireframe.Anchor.BottomLeft);
        button.X = ScreenMetrics.MarginX + AbandonButtonWidth + BottomButtonSpacing;
        button.Y = -ScreenMetrics.MarginY;
        button.Click += async (_, _) => await OfferDrawSafely(drawViewModel);
        return button;
    }

    private static async Task OfferDrawSafely(MatchDrawViewModel drawViewModel)
    {
        try
        {
            await drawViewModel.OfferDraw();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The draw could not be offered because the connection is closed.", ex);
        }
    }
}
