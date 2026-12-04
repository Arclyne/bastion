using System;
using System.ComponentModel;
using Bastion.Client.Controls;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Wireframe;

namespace Bastion.Client.Screens.MainMenu.Leaderboard;

public sealed class LeaderboardRowView : Panel
{
    private const float RowWidth = PanelMetrics.ContentWidth - ScrollBarAllowance;
    private const float ScrollBarAllowance = 28;
    private const float RowHeight = 40;
    private const float PositionWidth = 30;
    private const float AvatarSize = 28;
    private const float AvatarRingWidth = 1.5f;
    private const float ContentSpacing = 10;

    private readonly LeaderboardViewModel _leaderboard;
    private readonly LeaderboardRowViewModel _row;
    private readonly AvatarView _avatarView;

    public LeaderboardRowView(LeaderboardViewModel leaderboard, LeaderboardRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(leaderboard);
        ArgumentNullException.ThrowIfNull(row);

        _leaderboard = leaderboard;
        _row = row;
        Width = RowWidth;
        WidthUnits = DimensionUnitType.Absolute;
        Height = RowHeight;
        HeightUnits = DimensionUnitType.Absolute;
        if (row.IsOwn)
        {
            AddOwnBackground();
        }

        var contentStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = ContentSpacing,
        };
        Label positionLabel = CreatePosition(row);
        _avatarView = CreateAvatar(row);
        row.PropertyChanged += HandleRowPropertyChanged;
        FrameworkElement identityElement = CreateIdentity(row);
        contentStackPanel.AddChild(positionLabel);
        contentStackPanel.AddChild(_avatarView);
        contentStackPanel.AddChild(identityElement);
        contentStackPanel.Anchor(Gum.Wireframe.Anchor.Left);
        contentStackPanel.X = PanelMetrics.RowContentPaddingX;
        Label eloLabel = CreateElo(row);
        Button profileButton = CreateProfileButton();
        AddChild(contentStackPanel);
        AddChild(eloLabel);
        AddChild(profileButton);
    }

    public static VisualTemplate CreateTemplate(LeaderboardViewModel leaderboard)
    {
        ArgumentNullException.ThrowIfNull(leaderboard);

        return new VisualTemplate(item => CreateVisual(leaderboard, item));
    }

    private void AddOwnBackground()
    {
        RectangleRuntime background = ShapeFactory.CreateRounded(Palette.Selected, PanelMetrics.RowRadius);
        ShapeFactory.InsertBehindContent(Visual, background);
    }

    private static Label CreatePosition(LeaderboardRowViewModel row)
    {
        TextStyle positionStyle = row.IsTopThree
            ? TextStyleCatalog.LeaderboardTopPosition
            : TextStyleCatalog.LeaderboardPosition;
        Label positionLabel = ViewFactory.CreateUntranslatedLabel(row.PositionText, positionStyle);
        ViewFactory.SetFixedWidth(positionLabel, PositionWidth);
        ViewFactory.CenterVertically(positionLabel);
        return positionLabel;
    }

    private static AvatarView CreateAvatar(LeaderboardRowViewModel row)
    {
        var avatarView = new AvatarView(AvatarSize, Palette.BorderStrong, AvatarRingWidth)
        {
            IconId = row.Avatar.IconId,
            Photo = row.PhotoBytes,
        };
        ViewFactory.CenterVertically(avatarView);
        return avatarView;
    }

    private void HandleRowPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LeaderboardRowViewModel.PhotoBytes))
        {
            _avatarView.Photo = _row.PhotoBytes;
        }
    }

    private static FrameworkElement CreateIdentity(LeaderboardRowViewModel row)
    {
        Label nicknameLabel = ViewFactory.CreateUntranslatedLabel(row.Nickname, TextStyleCatalog.LeaderboardNickname);
        if (!row.HasDetail)
        {
            ViewFactory.CenterVertically(nicknameLabel);
            return nicknameLabel;
        }

        Label detailLabel = ViewFactory.CreateUntranslatedLabel(row.DetailText, TextStyleCatalog.Hint);
        return ViewFactory.CreateCenteredLines(nicknameLabel, detailLabel);
    }

    private static Label CreateElo(LeaderboardRowViewModel row)
    {
        Label eloLabel = ViewFactory.CreateUntranslatedLabel(row.EloText, TextStyleCatalog.LeaderboardElo);
        eloLabel.Anchor(Gum.Wireframe.Anchor.Right);
        eloLabel.X = -PanelMetrics.RowContentPaddingX;
        return eloLabel;
    }

    private static GraphicalUiElement CreateVisual(LeaderboardViewModel leaderboard, object? item)
    {
        LeaderboardRowViewModel row = ViewFactory.RequireRow<LeaderboardRowViewModel>(item);
        var leaderboardRowView = new LeaderboardRowView(leaderboard, row);
        return leaderboardRowView.Visual;
    }

    private Button CreateProfileButton()
    {
        Button profileButton = ViewFactory.CreateUntranslatedButton(string.Empty, RowWidth, RowHeight);
        ShapeFactory.HideDefaultParts(profileButton);
        profileButton.Click += HandleProfileClick;
        return profileButton;
    }

    private void HandleProfileClick(object? sender, EventArgs e)
    {
        _leaderboard.RequestProfile(_row);
    }
}
