using System;
using Bastion.Client.Localization;
using Bastion.Client.Screens.Reports;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;

namespace Bastion.Client.Screens.MainMenu.Friends.Roster;

public sealed class FriendActionsMenu : Panel
{
    private const float MenuWidth = PanelMetrics.ContentWidth;
    private const float PaddingX = 16;
    private const float PaddingTop = 14;
    private const float PaddingBottom = 16;
    private const float ItemSpacing = 8;
    private const float ItemHeight = 40;
    private const int HorizontalSideCount = 2;
    private const float ItemWidth = MenuWidth - (PaddingX * HorizontalSideCount);

    private readonly FriendActionsViewModel _actions;
    private readonly ReportDialogViewModel _reportDialog;

    public FriendActionsMenu(FriendActionsViewModel actions, ReportDialogViewModel reportDialog)
    {
        ArgumentNullException.ThrowIfNull(actions);
        ArgumentNullException.ThrowIfNull(reportDialog);

        _actions = actions;
        _reportDialog = reportDialog;
        BindingContext = actions;
        Width = MenuWidth;
        WidthUnits = DimensionUnitType.Absolute;
        Height = PaddingBottom;
        HeightUnits = DimensionUnitType.RelativeToChildren;
        SetBinding(nameof(IsVisible), nameof(FriendActionsViewModel.IsMenuOpen));
        StackPanel contentStackPanel = CreateContent();
        AddChild(contentStackPanel);
        CardSkin.Apply(Visual);
    }

    private StackPanel CreateContent()
    {
        Label nicknameLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(FriendActionsViewModel.Nickname),
            TextStyleCatalog.IdentityName);

        Button viewProfileButton = CreateItem(nameof(Strings.FriendsViewProfile), ButtonLookCatalog.Secondary);
        viewProfileButton.Click += HandleViewProfileClick;
        Button sendMessageButton = CreateItem(nameof(Strings.FriendsSendMessage), ButtonLookCatalog.Secondary);
        sendMessageButton.Click += HandleSendMessageClick;
        Button challengeButton = CreateItem(nameof(Strings.FriendsChallenge), ButtonLookCatalog.Secondary);
        challengeButton.SetBinding(nameof(IsEnabled), nameof(FriendActionsViewModel.IsFriendConnected));
        challengeButton.Click += HandleChallengeClick;
        Button removeButton = CreateItem(nameof(Strings.FriendsRemoveFriend), ButtonLookCatalog.Secondary);
        removeButton.Click += HandleRemoveClick;
        Button reportButton = CreateItem(nameof(Strings.ReportPlayer), ButtonLookCatalog.Secondary);
        reportButton.Click += HandleReportClick;
        Button cancelButton = CreateItem(nameof(Strings.FriendsCancel), ButtonLookCatalog.Pill);
        cancelButton.Click += HandleCancelClick;

        var contentStackPanel = new StackPanel
        {
            X = PaddingX,
            Y = PaddingTop,
            Spacing = ItemSpacing,
        };
        contentStackPanel.AddChild(nicknameLabel);
        contentStackPanel.AddChild(viewProfileButton);
        contentStackPanel.AddChild(sendMessageButton);
        contentStackPanel.AddChild(challengeButton);
        contentStackPanel.AddChild(removeButton);
        contentStackPanel.AddChild(reportButton);
        contentStackPanel.AddChild(cancelButton);
        return contentStackPanel;
    }

    private static Button CreateItem(string textKey, ButtonLook buttonLook)
    {
        Button itemButton = ViewFactory.CreateButton(textKey, ItemWidth, ItemHeight);
        ButtonSkin.CreateAndAttach(itemButton, buttonLook);
        return itemButton;
    }

    private void HandleViewProfileClick(object? sender, EventArgs e)
    {
        _actions.RequestProfile();
    }

    private void HandleSendMessageClick(object? sender, EventArgs e)
    {
        _actions.RequestMessage();
    }

    private void HandleChallengeClick(object? sender, EventArgs e)
    {
        _actions.RequestChallenge();
    }

    private void HandleRemoveClick(object? sender, EventArgs e)
    {
        _actions.AskRemoval();
    }

    private void HandleReportClick(object? sender, EventArgs e)
    {
        string nickname = _actions.Nickname;
        _actions.CloseAll();
        _reportDialog.OpenFromFriends(nickname);
    }

    private void HandleCancelClick(object? sender, EventArgs e)
    {
        _actions.CloseAll();
    }
}
