using System;
using System.Collections.ObjectModel;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms;
using Gum.Forms.Controls;
using Gum.Forms.DefaultVisuals.V3;
using Gum.Wireframe;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Friends.Roster;

public sealed class FriendListView : StackPanel
{
    private const float ListWidth = PanelMetrics.ContentWidth;
    private const float FilterHeight = 44;
    private const float AddFriendButtonWidth = 150;
    private const float ScrollHeight = 460;
    private const float FilterFieldWidth = ListWidth - AddFriendButtonWidth - PanelMetrics.SectionSpacing;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(FriendListView));

    private readonly FriendsPanelViewModel _friendsPanelViewModel;

    public FriendListView(FriendsPanelViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        _friendsPanelViewModel = viewModel;
        Width = ListWidth;
        WidthUnits = DimensionUnitType.Absolute;
        Spacing = PanelMetrics.SectionSpacing;

        StackPanel filterRowStackPanel = CreateFilterRow();
        ScrollViewer groupsScrollViewer = CreateGroups();
        Label emptyLabel = ViewFactory.CreateToggledLabel(
            nameof(Strings.FriendsEmptyTitle),
            nameof(FriendsPanelViewModel.IsEmpty),
            TextStyleCatalog.NoticeTitle);
        Label noMatchLabel = CreateNoMatchLabel();
        StackPanel loadFailureStackPanel = CreateLoadFailure();
        AddChild(filterRowStackPanel);
        AddChild(groupsScrollViewer);
        AddChild(emptyLabel);
        AddChild(noMatchLabel);
        AddChild(loadFailureStackPanel);
    }

    private StackPanel CreateFilterRow()
    {
        var filterTextField = new TextField
        {
            Placeholder = nameof(Strings.FriendsFilterPlaceholder),
            Width = FilterFieldWidth,
            Height = FilterHeight,
        };
        filterTextField.SetBinding(nameof(TextField.Text), nameof(FriendsPanelViewModel.FilterText));

        Button addFriendButton = ViewFactory.CreateButton(
            nameof(Strings.FriendsAddFriend),
            AddFriendButtonWidth,
            FilterHeight);
        ButtonSkin.CreateAndAttach(addFriendButton, ButtonLookCatalog.Secondary);
        addFriendButton.Click += HandleAddFriendClick;

        var rowStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = PanelMetrics.SectionSpacing,
        };
        rowStackPanel.AddChild(filterTextField);
        rowStackPanel.AddChild(addFriendButton);
        return rowStackPanel;
    }

    private void HandleAddFriendClick(object? sender, EventArgs e)
    {
        _friendsPanelViewModel.OpenAddFriend();
    }

    private ScrollViewer CreateGroups()
    {
        ScrollViewer groupsScrollViewer = ViewFactory.CreateScrollList<ScrollViewer>(ListWidth, ScrollHeight);
        Label connectedTitleLabel = ViewFactory.CreateBoundNotice(
            nameof(FriendsPanelViewModel.ConnectedGroupTitle),
            nameof(FriendsPanelViewModel.HasConnectedFriends),
            TextStyleCatalog.SectionLabel);
        Label offlineTitleLabel = ViewFactory.CreateBoundNotice(
            nameof(FriendsPanelViewModel.OfflineGroupTitle),
            nameof(FriendsPanelViewModel.HasOfflineFriends),
            TextStyleCatalog.SectionLabel);
        ItemsControl connectedRowsItemsControl = CreateRows(_friendsPanelViewModel.ConnectedFriends);
        ItemsControl offlineRowsItemsControl = CreateRows(_friendsPanelViewModel.OfflineFriends);
        groupsScrollViewer.InnerPanel.AddChild(connectedTitleLabel.Visual);
        groupsScrollViewer.InnerPanel.AddChild(connectedRowsItemsControl.Visual);
        groupsScrollViewer.InnerPanel.AddChild(offlineTitleLabel.Visual);
        groupsScrollViewer.InnerPanel.AddChild(offlineRowsItemsControl.Visual);
        return groupsScrollViewer;
    }

    private ItemsControl CreateRows(ObservableCollection<FriendRowViewModel> friends)
    {
        var rowsItemsControl = new ItemsControl
        {
            Width = ListWidth,
            WidthUnits = DimensionUnitType.Absolute,
        };
        ShapeFactory.HideDefaultParts(rowsItemsControl);
        var rowsVisual = (ScrollViewerVisual)rowsItemsControl.Visual;
        rowsVisual.MakeSizedToChildren();
        rowsItemsControl.VisualTemplate = new VisualTemplate(CreateRowVisual);
        rowsItemsControl.Items = friends;
        return rowsItemsControl;
    }

    private GraphicalUiElement CreateRowVisual(object? item)
    {
        FriendRowViewModel friend = ViewFactory.RequireRow<FriendRowViewModel>(item);
        var friendRowView = new FriendRowView(friend, _friendsPanelViewModel.Actions);
        return friendRowView.Visual;
    }

    private static Label CreateNoMatchLabel()
    {
        return ViewFactory.CreateBoundNotice(
            nameof(FriendsPanelViewModel.NoMatchText),
            nameof(FriendsPanelViewModel.HasNoMatch),
            TextStyleCatalog.NoticeTitle);
    }

    private StackPanel CreateLoadFailure()
    {
        StackPanel failureStackPanel = ViewFactory.CreateLoadFailure(
            nameof(Strings.FriendsLoadFailed),
            nameof(Strings.FriendsRetry),
            HandleRetryClick);
        failureStackPanel.SetBinding(nameof(IsVisible), nameof(FriendsPanelViewModel.HasLoadFailed));
        return failureStackPanel;
    }

    private async void HandleRetryClick(object? sender, EventArgs e)
    {
        try
        {
            await _friendsPanelViewModel.LoadFriends();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The friend list could not be reloaded because the connection is closed.", ex);
        }
    }
}
