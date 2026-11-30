using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading.Tasks;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Ranking;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Leaderboard;

public sealed class LeaderboardPanel : Panel
{
    private const float ContentWidth = PanelMetrics.ContentWidth;
    private const float ContentSpacing = PanelMetrics.SectionSpacing;
    private const float ButtonHeight = 36;
    private const float TabSpacing = 4;
    private const float ScopeTabWidth = (ContentWidth - TabSpacing) / ScopeTabCount;
    private const float ModeTabWidth = (ContentWidth - (TabSpacing * ModeTabGapCount)) / ModeTabCount;
    private const float SearchRowHeight = 40;
    private const float SearchButtonWidth = 96;
    private const float SearchFieldWidth = ContentWidth - SearchButtonWidth - ContentSpacing;
    private const float RowsHeight = 200;
    private const float SearchResultsHeight = 320;
    private const float PagerButtonWidth = 110;
    private const float AddFriendButtonWidth = 140;
    private const float NoQualifiedFriendsTextWidth = ContentWidth - AddFriendButtonWidth - ContentSpacing;
    private const float BackButtonWidth = 180;
    private const int ScopeTabCount = 2;
    private const int ModeTabCount = 3;
    private const int ModeTabGapCount = ModeTabCount - 1;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(LeaderboardPanel));

    private readonly LeaderboardViewModel _viewModel;
    private readonly MatchSearchViewModel _matchSearchViewModel;
    private readonly Panel _ownRowPanel;

    public LeaderboardPanel(
        LeaderboardViewModel viewModel,
        MatchSearchViewModel matchSearchViewModel,
        EventHandler handleAddFriendClick)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(matchSearchViewModel);
        ArgumentNullException.ThrowIfNull(handleAddFriendClick);

        _viewModel = viewModel;
        _matchSearchViewModel = matchSearchViewModel;
        _ownRowPanel = new Panel
        {
            Width = ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            HeightUnits = DimensionUnitType.RelativeToChildren,
        };
        BindingContext = viewModel;
        Width = PanelMetrics.SidePanelWidth;
        WidthUnits = DimensionUnitType.Absolute;
        Height = PanelMetrics.SidePanelHeight;
        HeightUnits = DimensionUnitType.Absolute;
        this.SetBinding(nameof(IsVisible), nameof(LeaderboardViewModel.IsOpen));

        var contentStackPanel = new StackPanel
        {
            X = PanelMetrics.SidePanelPaddingX,
            Y = PanelMetrics.SidePanelPaddingTop,
            Width = ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Spacing = ContentSpacing,
        };
        Panel headerPanel = CreateHeader();
        StackPanel scopeTabsStackPanel = CreateScopeTabs();
        StackPanel modeTabsStackPanel = CreateModeTabs();
        StackPanel searchRowStackPanel = CreateSearchRow();
        StackPanel rankingStackPanel = CreateRanking(handleAddFriendClick);
        StackPanel searchResultsStackPanel = CreateSearchResults();
        contentStackPanel.AddChild(headerPanel);
        contentStackPanel.AddChild(scopeTabsStackPanel);
        contentStackPanel.AddChild(modeTabsStackPanel);
        contentStackPanel.AddChild(searchRowStackPanel);
        contentStackPanel.AddChild(rankingStackPanel);
        contentStackPanel.AddChild(searchResultsStackPanel);
        AddChild(contentStackPanel);
        CardSkin.Apply(Visual);
        ShowOwnRow();
        viewModel.PropertyChanged += HandleViewModelPropertyChanged;
    }

    private Panel CreateHeader()
    {
        Label titleLabel = ViewFactory.CreateLabel(nameof(Strings.LeaderboardTitle), TextStyleCatalog.LeaderboardTitle);
        ViewFactory.CenterVertically(titleLabel);
        Button closeButton = ViewFactory.CreateButton(
            nameof(Strings.LeaderboardCloseButton),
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

    private StackPanel CreateScopeTabs()
    {
        TabButton globalTabButton = CreateScopeTab(
            nameof(Strings.LeaderboardGlobalTab),
            nameof(LeaderboardViewModel.IsGlobalScope),
            HandleGlobalTabClick);
        TabButton friendsTabButton = CreateScopeTab(
            nameof(Strings.LeaderboardFriendsTab),
            nameof(LeaderboardViewModel.IsFriendsScope),
            HandleFriendsTabClick);

        StackPanel rowStackPanel = CreateTabRow();
        rowStackPanel.AddChild(globalTabButton);
        rowStackPanel.AddChild(friendsTabButton);
        return rowStackPanel;
    }

    private static TabButton CreateScopeTab(string textKey, string selectedProperty, EventHandler handleClick)
    {
        Button button = CreateTabButton(textKey, ScopeTabWidth, handleClick);
        return new TabButton(button, selectedProperty, TabSpacing);
    }

    private static Button CreateTabButton(string textKey, float width, EventHandler handleClick)
    {
        Button button = ViewFactory.CreateButton(textKey, width, ButtonHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Pill);
        button.SetBinding(nameof(IsEnabled), nameof(LeaderboardViewModel.IsIdle));
        button.Click += handleClick;
        return button;
    }

    private void HandleGlobalTabClick(object? sender, EventArgs e)
    {
        _ = RunSafely(_viewModel.SelectScope(RankingScope.Global));
    }

    private void HandleFriendsTabClick(object? sender, EventArgs e)
    {
        _ = RunSafely(_viewModel.SelectScope(RankingScope.Friends));
    }

    private static StackPanel CreateTabRow()
    {
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = TabSpacing,
        };
    }

    private StackPanel CreateModeTabs()
    {
        TabButton classicTabButton = CreateModeTab(
            nameof(Strings.LeaderboardClassicTab),
            nameof(LeaderboardViewModel.IsClassicMode),
            HandleClassicTabClick);
        TabButton fourPlayersTabButton = CreateModeTab(
            nameof(Strings.LeaderboardFourPlayersTab),
            nameof(LeaderboardViewModel.IsFourPlayersMode),
            HandleFourPlayersTabClick);
        TabButton quickTabButton = CreateModeTab(
            nameof(Strings.LeaderboardQuickTab),
            nameof(LeaderboardViewModel.IsQuickMode),
            HandleQuickTabClick);

        StackPanel rowStackPanel = CreateTabRow();
        rowStackPanel.AddChild(classicTabButton);
        rowStackPanel.AddChild(fourPlayersTabButton);
        rowStackPanel.AddChild(quickTabButton);
        return rowStackPanel;
    }

    private static TabButton CreateModeTab(string textKey, string selectedProperty, EventHandler handleClick)
    {
        Button button = CreateTabButton(textKey, ModeTabWidth, handleClick);
        return new TabButton(button, selectedProperty, TabSpacing);
    }

    private void HandleClassicTabClick(object? sender, EventArgs e)
    {
        _ = RunSafely(_viewModel.SelectGameMode(RankingGameMode.Classic));
    }

    private void HandleFourPlayersTabClick(object? sender, EventArgs e)
    {
        _ = RunSafely(_viewModel.SelectGameMode(RankingGameMode.FourPlayers));
    }

    private void HandleQuickTabClick(object? sender, EventArgs e)
    {
        _ = RunSafely(_viewModel.SelectGameMode(RankingGameMode.Quick));
    }

    private StackPanel CreateSearchRow()
    {
        var searchTextField = new TextField
        {
            Placeholder = nameof(Strings.LeaderboardSearchPlaceholder),
            Width = SearchFieldWidth,
            Height = SearchRowHeight,
        };
        searchTextField.SetBinding(nameof(TextField.Text), nameof(LeaderboardViewModel.SearchText));

        Button searchButton = ViewFactory.CreateButton(
            nameof(Strings.LeaderboardSearch),
            SearchButtonWidth,
            SearchRowHeight);
        ButtonSkin.CreateAndAttach(searchButton, ButtonLookCatalog.Secondary);
        searchButton.SetBinding(nameof(IsEnabled), nameof(LeaderboardViewModel.IsIdle));
        searchButton.Click += HandleSearchClick;

        var rowStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = ContentSpacing,
        };
        rowStackPanel.AddChild(searchTextField);
        rowStackPanel.AddChild(searchButton);
        return rowStackPanel;
    }

    private void HandleSearchClick(object? sender, EventArgs e)
    {
        _ = RunSafely(_viewModel.Search());
    }

    private StackPanel CreateRanking(EventHandler handleAddFriendClick)
    {
        ItemsControl rowsItemsControl = CreateRowList(_viewModel, _viewModel.Rows, RowsHeight);
        StackPanel noQualifiedFriendsStackPanel = CreateNoQualifiedFriends(handleAddFriendClick);
        StackPanel loadFailureStackPanel = ViewFactory.CreateLoadFailure(
            nameof(Strings.LeaderboardLoadFailed),
            nameof(Strings.CommonRetryButton),
            HandleRetryClick);
        loadFailureStackPanel.SetBinding(nameof(IsVisible), nameof(LeaderboardViewModel.HasLoadFailed));
        Label connectionLostLabel = CreateConnectionLost();
        Panel pagerPanel = CreatePager();
        Panel findMatchPanel = CreateFindMatch();

        var rankingStackPanel = new StackPanel
        {
            Spacing = ContentSpacing,
        };
        rankingStackPanel.AddChild(rowsItemsControl);
        rankingStackPanel.AddChild(noQualifiedFriendsStackPanel);
        rankingStackPanel.AddChild(loadFailureStackPanel);
        rankingStackPanel.AddChild(connectionLostLabel);
        rankingStackPanel.AddChild(pagerPanel);
        rankingStackPanel.AddChild(_ownRowPanel);
        rankingStackPanel.AddChild(findMatchPanel);
        rankingStackPanel.SetBinding(nameof(IsVisible), nameof(LeaderboardViewModel.IsRankingShown));
        return rankingStackPanel;
    }

    private static ItemsControl CreateRowList(
        LeaderboardViewModel leaderboard,
        ObservableCollection<LeaderboardRowViewModel> rows,
        float height)
    {
        ItemsControl rowsItemsControl = ViewFactory.CreateScrollList<ItemsControl>(ContentWidth, height);
        rowsItemsControl.VisualTemplate = LeaderboardRowView.CreateTemplate(leaderboard);
        rowsItemsControl.Items = rows;
        return rowsItemsControl;
    }

    private static StackPanel CreateNoQualifiedFriends(EventHandler handleAddFriendClick)
    {
        Label messageLabel = ViewFactory.CreateLabel(
            nameof(Strings.LeaderboardNoQualifiedFriends),
            TextStyleCatalog.NoticeMessage,
            NoQualifiedFriendsTextWidth);
        ViewFactory.CenterVertically(messageLabel);
        Button addFriendButton = ViewFactory.CreateButton(
            nameof(Strings.LeaderboardAddFriend),
            AddFriendButtonWidth,
            ButtonHeight);
        ButtonSkin.CreateAndAttach(addFriendButton, ButtonLookCatalog.Secondary);
        addFriendButton.Click += handleAddFriendClick;

        var noticeStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = ContentSpacing,
        };
        noticeStackPanel.AddChild(messageLabel);
        noticeStackPanel.AddChild(addFriendButton);
        noticeStackPanel.SetBinding(nameof(IsVisible), nameof(LeaderboardViewModel.HasNoQualifiedFriends));
        return noticeStackPanel;
    }

    private void HandleRetryClick(object? sender, EventArgs e)
    {
        _ = RunSafely(_viewModel.Reload());
    }

    private static Label CreateConnectionLost()
    {
        Label connectionLostLabel = ViewFactory.CreateLabel(
            nameof(Strings.LeaderboardConnectionLost),
            TextStyleCatalog.FieldError,
            ContentWidth);
        connectionLostLabel.SetBinding(nameof(IsVisible), nameof(LeaderboardViewModel.IsConnectionLost));
        return connectionLostLabel;
    }

    private Panel CreatePager()
    {
        Button previousButton = CreatePagerButton(
            nameof(Strings.LeaderboardPrevious),
            nameof(LeaderboardViewModel.CanGoToPreviousPage),
            HandlePreviousClick);
        previousButton.Anchor(Gum.Wireframe.Anchor.Left);
        Label pageLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(LeaderboardViewModel.PageText),
            TextStyleCatalog.Hint);
        ViewFactory.CenterHorizontally(pageLabel);
        ViewFactory.CenterVertically(pageLabel);
        Button nextButton = CreatePagerButton(
            nameof(Strings.LeaderboardNext),
            nameof(LeaderboardViewModel.CanGoToNextPage),
            HandleNextClick);
        nextButton.Anchor(Gum.Wireframe.Anchor.Right);

        Panel pagerPanel = CreateFullWidthRow();
        pagerPanel.AddChild(previousButton);
        pagerPanel.AddChild(pageLabel);
        pagerPanel.AddChild(nextButton);
        pagerPanel.SetBinding(nameof(IsVisible), nameof(LeaderboardViewModel.HasPage));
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

    private Panel CreateFindMatch()
    {
        Button findMatchButton = ViewFactory.CreateButton(
            nameof(Strings.LeaderboardFindMatch),
            ContentWidth,
            ButtonHeight);
        ButtonSkin.CreateAndAttach(findMatchButton, ButtonLookCatalog.Primary);
        findMatchButton.BindingContext = _matchSearchViewModel;
        findMatchButton.SetBinding(nameof(IsEnabled), nameof(MatchSearchViewModel.CanStartSearch));
        findMatchButton.Click += HandleFindMatchClick;
        return ViewFactory.CreateToggledContainer(findMatchButton, nameof(LeaderboardViewModel.IsOwnRowUnqualified));
    }

    private void HandleFindMatchClick(object? sender, EventArgs e)
    {
        _ = RunSafely(_matchSearchViewModel.StartSearch());
    }

    private StackPanel CreateSearchResults()
    {
        Button backButton = ViewFactory.CreateButton(
            nameof(Strings.LeaderboardBackToRanking),
            BackButtonWidth,
            ButtonHeight);
        ButtonSkin.CreateAndAttach(backButton, ButtonLookCatalog.Pill);
        backButton.Click += HandleBackToRankingClick;
        Label noResultsLabel = ViewFactory.CreateBoundNotice(
            nameof(LeaderboardViewModel.NoSearchResultsText),
            nameof(LeaderboardViewModel.HasNoSearchResults),
            TextStyleCatalog.NoticeTitle);
        Label searchFailedLabel = ViewFactory.CreateToggledLabel(
            nameof(Strings.LeaderboardSearchFailed),
            nameof(LeaderboardViewModel.HasSearchFailed),
            TextStyleCatalog.FieldError);
        ItemsControl resultsItemsControl = CreateRowList(_viewModel, _viewModel.SearchResults, SearchResultsHeight);

        var searchStackPanel = new StackPanel
        {
            Spacing = ContentSpacing,
        };
        searchStackPanel.AddChild(backButton);
        searchStackPanel.AddChild(noResultsLabel);
        searchStackPanel.AddChild(searchFailedLabel);
        searchStackPanel.AddChild(resultsItemsControl);
        searchStackPanel.SetBinding(nameof(IsVisible), nameof(LeaderboardViewModel.IsSearchShown));
        return searchStackPanel;
    }

    private void HandleBackToRankingClick(object? sender, EventArgs e)
    {
        _viewModel.ClearSearch();
    }

    private void ShowOwnRow()
    {
        ViewFactory.ClearRows(_ownRowPanel.Visual);
        var ownRowView = new LeaderboardRowView(_viewModel, _viewModel.OwnRow);
        _ownRowPanel.AddChild(ownRowView);
    }

    private void HandleViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(LeaderboardViewModel.OwnRow))
        {
            return;
        }

        ShowOwnRow();
    }

    private static async Task RunSafely(Task task)
    {
        try
        {
            await task;
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("A leaderboard panel request was not completed because the connection is closed.", ex);
        }
    }
}
