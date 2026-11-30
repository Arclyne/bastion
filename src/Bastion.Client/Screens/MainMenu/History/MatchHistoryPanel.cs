using System;
using System.Threading.Tasks;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Networking.MatchHistory;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using log4net;

namespace Bastion.Client.Screens.MainMenu.History;

public sealed class MatchHistoryPanel : Panel
{
    private const float ContentWidth = PanelMetrics.ContentWidth;
    private const float ContentSpacing = PanelMetrics.SectionSpacing;
    private const float ButtonHeight = 36;
    private const float TabSpacing = 4;
    private const int ModeTabCount = 4;
    private const int ModeTabGapCount = ModeTabCount - OneTab;
    private const int EndTabCount = 5;
    private const int EndTabGapCount = EndTabCount - OneTab;
    private const int OneTab = 1;
    private const float ModeTabWidth = (ContentWidth - (TabSpacing * ModeTabGapCount)) / ModeTabCount;
    private const float EndTabWidth = (ContentWidth - (TabSpacing * EndTabGapCount)) / EndTabCount;
    private const float RowsHeight = 380;
    private const float PagerButtonWidth = 110;
    private const float EmptyActionWidth = 180;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchHistoryPanel));

    private readonly MatchHistoryViewModel _viewModel;
    private readonly MatchSearchViewModel _matchSearchViewModel;

    public MatchHistoryPanel(MatchHistoryViewModel viewModel, MatchSearchViewModel matchSearchViewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(matchSearchViewModel);

        _viewModel = viewModel;
        _matchSearchViewModel = matchSearchViewModel;
        BindingContext = viewModel;
        Width = PanelMetrics.SidePanelWidth;
        WidthUnits = DimensionUnitType.Absolute;
        Height = PanelMetrics.SidePanelHeight;
        HeightUnits = DimensionUnitType.Absolute;
        this.SetBinding(nameof(IsVisible), nameof(MatchHistoryViewModel.IsOpen));

        var contentStackPanel = new StackPanel
        {
            X = PanelMetrics.SidePanelPaddingX,
            Y = PanelMetrics.SidePanelPaddingTop,
            Width = ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Spacing = ContentSpacing,
        };
        Panel headerPanel = CreateHeader();
        StackPanel modeTabsStackPanel = CreateModeTabs();
        StackPanel endTabsStackPanel = CreateEndTabs();
        ItemsControl rowsItemsControl = CreateRowList();
        StackPanel noMatchesStackPanel = CreateNoMatches();
        StackPanel noFilteredMatchesStackPanel = CreateNoFilteredMatches();
        StackPanel loadFailureStackPanel = ViewFactory.CreateLoadFailure(
            nameof(Strings.MatchHistoryLoadFailed),
            nameof(Strings.CommonRetryButton),
            HandleRetryClick);
        loadFailureStackPanel.SetBinding(nameof(IsVisible), nameof(MatchHistoryViewModel.HasLoadFailed));
        Label connectionLostLabel = ViewFactory.CreateLabel(
            nameof(Strings.MatchHistoryConnectionLost),
            TextStyleCatalog.FieldError,
            ContentWidth);
        connectionLostLabel.SetBinding(nameof(IsVisible), nameof(MatchHistoryViewModel.IsConnectionLost));
        Label guestAccountLabel = ViewFactory.CreateLabel(
            nameof(Strings.RegisteredAccountsOnly),
            TextStyleCatalog.FieldError,
            ContentWidth);
        guestAccountLabel.SetBinding(nameof(IsVisible), nameof(MatchHistoryViewModel.IsGuestAccount));
        Panel pagerPanel = CreatePager();
        contentStackPanel.AddChild(headerPanel);
        contentStackPanel.AddChild(modeTabsStackPanel);
        contentStackPanel.AddChild(endTabsStackPanel);
        contentStackPanel.AddChild(rowsItemsControl);
        contentStackPanel.AddChild(noMatchesStackPanel);
        contentStackPanel.AddChild(noFilteredMatchesStackPanel);
        contentStackPanel.AddChild(loadFailureStackPanel);
        contentStackPanel.AddChild(connectionLostLabel);
        contentStackPanel.AddChild(guestAccountLabel);
        contentStackPanel.AddChild(pagerPanel);
        AddChild(contentStackPanel);
        CardSkin.Apply(Visual);
    }

    private Panel CreateHeader()
    {
        Label titleLabel = ViewFactory.CreateLabel(
            nameof(Strings.MatchHistoryTitle),
            TextStyleCatalog.LeaderboardTitle);
        ViewFactory.CenterVertically(titleLabel);
        Button closeButton = ViewFactory.CreateButton(
            nameof(Strings.MatchHistoryCloseButton),
            ButtonHeight,
            ButtonHeight);
        ButtonSkin.CreateAndAttach(closeButton, ButtonLookCatalog.Pill);
        closeButton.Anchor(Gum.Wireframe.Anchor.Right);
        closeButton.Click += HandleCloseClick;
        Panel headerPanel = CreateFullWidthRow();
        headerPanel.AddChild(titleLabel);
        headerPanel.AddChild(closeButton);
        return headerPanel;
    }

    private void HandleCloseClick(object? sender, EventArgs e)
    {
        _viewModel.Close();
    }

    private static Panel CreateFullWidthRow()
    {
        return new Panel
        {
            Width = ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Height = ButtonHeight,
            HeightUnits = DimensionUnitType.Absolute,
        };
    }

    private StackPanel CreateModeTabs()
    {
        TabButton anyModeTabButton = CreateModeTab(
            nameof(Strings.MatchHistoryAnyTab),
            nameof(MatchHistoryViewModel.IsAnyGameMode),
            HistoryModeFilter.Any);
        TabButton classicTabButton = CreateModeTab(
            nameof(Strings.MatchHistoryClassicTab),
            nameof(MatchHistoryViewModel.IsClassicMode),
            HistoryModeFilter.Classic);
        TabButton fourPlayersTabButton = CreateModeTab(
            nameof(Strings.MatchHistoryFourPlayersTab),
            nameof(MatchHistoryViewModel.IsFourPlayersMode),
            HistoryModeFilter.FourPlayers);
        TabButton quickTabButton = CreateModeTab(
            nameof(Strings.MatchHistoryQuickTab),
            nameof(MatchHistoryViewModel.IsQuickMode),
            HistoryModeFilter.Quick);
        StackPanel rowStackPanel = CreateTabRow();
        rowStackPanel.AddChild(anyModeTabButton);
        rowStackPanel.AddChild(classicTabButton);
        rowStackPanel.AddChild(fourPlayersTabButton);
        rowStackPanel.AddChild(quickTabButton);
        return rowStackPanel;
    }

    private TabButton CreateModeTab(string textKey, string selectedProperty, HistoryModeFilter gameMode)
    {
        EventHandler selectGameMode = (sender, e) => _ = RunSafely(_viewModel.SelectGameMode(gameMode));
        Button button = CreateTabButton(textKey, ModeTabWidth, selectGameMode);
        return new TabButton(button, selectedProperty, TabSpacing);
    }

    private StackPanel CreateEndTabs()
    {
        TabButton anyEndTabButton = CreateEndTab(
            nameof(Strings.MatchHistoryAnyTab),
            nameof(MatchHistoryViewModel.IsAnyEndReason),
            HistoryEndFilter.Any);
        TabButton goalTabButton = CreateEndTab(
            nameof(Strings.MatchHistoryGoalTab),
            nameof(MatchHistoryViewModel.IsGoalEnd),
            HistoryEndFilter.Goal);
        TabButton timeoutTabButton = CreateEndTab(
            nameof(Strings.MatchHistoryTimeoutTab),
            nameof(MatchHistoryViewModel.IsTimeoutEnd),
            HistoryEndFilter.Timeout);
        TabButton drawTabButton = CreateEndTab(
            nameof(Strings.MatchHistoryDrawTab),
            nameof(MatchHistoryViewModel.IsDrawEnd),
            HistoryEndFilter.Draw);
        TabButton abandonmentTabButton = CreateEndTab(
            nameof(Strings.MatchHistoryAbandonmentTab),
            nameof(MatchHistoryViewModel.IsAbandonmentEnd),
            HistoryEndFilter.Abandonment);
        StackPanel rowStackPanel = CreateTabRow();
        rowStackPanel.AddChild(anyEndTabButton);
        rowStackPanel.AddChild(goalTabButton);
        rowStackPanel.AddChild(timeoutTabButton);
        rowStackPanel.AddChild(drawTabButton);
        rowStackPanel.AddChild(abandonmentTabButton);
        return rowStackPanel;
    }

    private TabButton CreateEndTab(string textKey, string selectedProperty, HistoryEndFilter endReason)
    {
        EventHandler selectEndReason = (sender, e) => _ = RunSafely(_viewModel.SelectEndReason(endReason));
        Button button = CreateTabButton(textKey, EndTabWidth, selectEndReason);
        return new TabButton(button, selectedProperty, TabSpacing);
    }

    private static Button CreateTabButton(string textKey, float width, EventHandler handleClick)
    {
        Button button = ViewFactory.CreateButton(textKey, width, ButtonHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Pill);
        button.SetBinding(nameof(IsEnabled), nameof(MatchHistoryViewModel.IsIdle));
        button.Click += handleClick;
        return button;
    }

    private static StackPanel CreateTabRow()
    {
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = TabSpacing,
        };
    }

    private ItemsControl CreateRowList()
    {
        ItemsControl rowsItemsControl = ViewFactory.CreateScrollList<ItemsControl>(ContentWidth, RowsHeight);
        rowsItemsControl.VisualTemplate = MatchHistoryRowView.CreateTemplate();
        rowsItemsControl.Items = _viewModel.Rows;
        rowsItemsControl.SetBinding(nameof(IsVisible), nameof(MatchHistoryViewModel.HasPage));
        return rowsItemsControl;
    }

    private StackPanel CreateNoMatches()
    {
        Button findMatchButton = CreateEmptyAction(nameof(Strings.MatchHistoryFindMatch), ButtonLookCatalog.Primary);
        findMatchButton.BindingContext = _matchSearchViewModel;
        findMatchButton.SetBinding(nameof(IsEnabled), nameof(MatchSearchViewModel.CanStartSearch));
        findMatchButton.Click += HandleFindMatchClick;
        return CreateEmptyState(
            nameof(Strings.MatchHistoryNoMatches),
            findMatchButton,
            nameof(MatchHistoryViewModel.HasNoMatches));
    }

    private void HandleFindMatchClick(object? sender, EventArgs e)
    {
        _viewModel.Close();
        _ = RunSafely(_matchSearchViewModel.StartSearch());
    }

    private StackPanel CreateNoFilteredMatches()
    {
        Button clearFiltersButton = CreateEmptyAction(
            nameof(Strings.MatchHistoryClearFilters),
            ButtonLookCatalog.Secondary);
        clearFiltersButton.SetBinding(nameof(IsEnabled), nameof(MatchHistoryViewModel.IsIdle));
        clearFiltersButton.Click += HandleClearFiltersClick;
        return CreateEmptyState(
            nameof(Strings.MatchHistoryNoFilteredMatches),
            clearFiltersButton,
            nameof(MatchHistoryViewModel.HasNoFilteredMatches));
    }

    private void HandleClearFiltersClick(object? sender, EventArgs e)
    {
        _ = RunSafely(_viewModel.ClearFilters());
    }

    private static Button CreateEmptyAction(string textKey, ButtonLook buttonLook)
    {
        Button button = ViewFactory.CreateButton(textKey, EmptyActionWidth, ButtonHeight);
        ButtonSkin.CreateAndAttach(button, buttonLook);
        return button;
    }

    private static StackPanel CreateEmptyState(string messageKey, Button actionButton, string visibilityProperty)
    {
        Label messageLabel = ViewFactory.CreateLabel(messageKey, TextStyleCatalog.NoticeMessage, ContentWidth);
        var emptyStackPanel = new StackPanel
        {
            Spacing = ContentSpacing,
        };
        emptyStackPanel.AddChild(messageLabel);
        emptyStackPanel.AddChild(actionButton);
        emptyStackPanel.SetBinding(nameof(IsVisible), visibilityProperty);
        return emptyStackPanel;
    }

    private void HandleRetryClick(object? sender, EventArgs e)
    {
        _ = RunSafely(_viewModel.Reload());
    }

    private Panel CreatePager()
    {
        Button previousButton = CreatePagerButton(
            nameof(Strings.MatchHistoryPrevious),
            nameof(MatchHistoryViewModel.CanGoToPreviousPage),
            HandlePreviousClick);
        previousButton.Anchor(Gum.Wireframe.Anchor.Left);
        Label pageLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(MatchHistoryViewModel.PageText),
            TextStyleCatalog.Hint);
        ViewFactory.CenterHorizontally(pageLabel);
        ViewFactory.CenterVertically(pageLabel);
        Button nextButton = CreatePagerButton(
            nameof(Strings.MatchHistoryNext),
            nameof(MatchHistoryViewModel.CanGoToNextPage),
            HandleNextClick);
        nextButton.Anchor(Gum.Wireframe.Anchor.Right);
        Panel pagerPanel = CreateFullWidthRow();
        pagerPanel.AddChild(previousButton);
        pagerPanel.AddChild(pageLabel);
        pagerPanel.AddChild(nextButton);
        pagerPanel.SetBinding(nameof(IsVisible), nameof(MatchHistoryViewModel.HasPage));
        return pagerPanel;
    }

    private static Button CreatePagerButton(string textKey, string enabledProperty, EventHandler handleClick)
    {
        Button button = ViewFactory.CreateButton(textKey, PagerButtonWidth, ButtonHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Pill);
        button.SetBinding(nameof(IsEnabled), enabledProperty);
        button.Click += handleClick;
        return button;
    }

    private void HandlePreviousClick(object? sender, EventArgs e)
    {
        _ = RunSafely(_viewModel.GoToPreviousPage());
    }

    private void HandleNextClick(object? sender, EventArgs e)
    {
        _ = RunSafely(_viewModel.GoToNextPage());
    }

    private static async Task RunSafely(Task task)
    {
        try
        {
            await task;
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("A match history request was not completed because the connection is closed.", ex);
        }
    }
}
