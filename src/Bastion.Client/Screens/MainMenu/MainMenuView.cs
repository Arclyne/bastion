using System;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Screens.MainMenu.Chat;
using Bastion.Client.Screens.MainMenu.Friends;
using Bastion.Client.Screens.MainMenu.History;
using Bastion.Client.Screens.MainMenu.Leaderboard;
using Bastion.Client.Screens.MainMenu.Profile;
using Bastion.Client.Screens.MainMenu.Rooms;
using Bastion.Client.Screens.MainMenu.Security;
using Bastion.Client.Screens.MainMenu.Settings;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using log4net;

namespace Bastion.Client.Screens.MainMenu;

public sealed class MainMenuView : ScreenView, IEscapeKeyReceiver
{
    private const float SettingsWidth = 116;
    private const float HowToPlayWidth = 140;
    private const float SettingsOffsetY = (ChipHeight - ScreenMetrics.MenuPillHeight) / VerticalSideCount;
    private const float ChipHeight = 62;
    private const float ChipRadius = ChipHeight / RadiiPerHeight;
    private const int RadiiPerHeight = 2;
    private const float ChipPaddingLeft = 8;
    private const float ChipPaddingRight = 20;
    private const float ChipSpacing = 12;
    private const float ChipShadowOffsetY = 8;
    private const float ChipShadowBlur = 22;
    private const float AvatarSize = 46;
    private const float AvatarRingWidth = 2.5f;
    private const float IdentitySpacing = 3;
    private const float MenuCardWidth = 460;
    private const float MenuCardY = 164;
    private const float MenuCardPaddingX = 30;
    private const float MenuCardPaddingTop = 26;
    private const float MenuCardPaddingBottom = 30;
    private const float MenuCardContentWidth = MenuCardWidth - (MenuCardPaddingX * HorizontalSideCount);
    private const int HorizontalSideCount = 2;
    private const int VerticalSideCount = 2;
    private const float MenuCardSpacing = 20;
    private const float BrandSpacing = 3;
    private const float HeroHeight = 78;
    private const float HeroIconSize = 50;
    private const float HeroIconRadius = 14;
    private const float HeroPaddingX = 14;
    private const float HeroTextX = 78;
    private const float HeroTextSpacing = 3;
    private const float PrivateButtonWidth = (MenuCardContentWidth - PrivateButtonSpacing) / PrivateButtonsPerRow;
    private const float PrivateButtonHeight = 52;
    private const float PrivateButtonSpacing = 14;
    private const int PrivateButtonsPerRow = 2;
    private const float PillSpacing = 10;
    private const float FriendsPillWidth = 112;
    private const float ChatPillWidth = 92;
    private const float FriendsPillRightOffset = ScreenMetrics.MarginX + SettingsWidth + PillSpacing;
    private const float ChatPillRightOffset = FriendsPillRightOffset + FriendsPillWidth + PillSpacing;
    private const float LeaderboardPillWidth = 112;
    private const float LeaderboardPillRightOffset = ChatPillRightOffset + ChatPillWidth + PillSpacing;
    private const float PillRowY = ScreenMetrics.MarginY + SettingsOffsetY;
    private const float SidePanelGapY = 12;
    private const float InvitationToastOffsetY = 76;
    private const float SidePanelY = PillRowY + ScreenMetrics.MenuPillHeight + SidePanelGapY;
    private const float BadgeOverlap = 8;
    private const float SearchPanelMarginY = 88;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(MainMenuView));

    private readonly FriendsPanelViewModel _friendsPanelViewModel;
    private readonly MatchSearchViewModel _matchSearchViewModel;
    private readonly PrivateRoomViewModel _privateRoom;
    private readonly SettingsViewModel _settings;
    private readonly LeaderboardViewModel _leaderboard;
    private readonly PlayerCardViewModel _playerCard;
    private readonly MatchHistoryViewModel _matchHistory;

    public MainMenuView(
        MainMenuViewModel viewModel,
        FriendsPanelViewModel friendsPanelViewModel,
        MatchSearchViewModel matchSearchViewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(friendsPanelViewModel);
        ArgumentNullException.ThrowIfNull(matchSearchViewModel);

        _friendsPanelViewModel = friendsPanelViewModel;
        _matchSearchViewModel = matchSearchViewModel;
        _privateRoom = viewModel.PrivateRoom;
        _settings = viewModel.Settings;
        _leaderboard = viewModel.Leaderboard;
        _playerCard = viewModel.PlayerCard;
        _matchHistory = viewModel.MatchHistory;
        BindingContext = viewModel;
        var requestsBinding = new BadgeBinding(
            nameof(FriendRequestsViewModel.PendingCountText),
            nameof(FriendRequestsViewModel.HasPending));
        var unreadBinding = new BadgeBinding(nameof(ChatTabViewModel.UnreadText), nameof(ChatTabViewModel.HasUnread));
        Panel identityChipPanel = CreateIdentityChip();
        Button settingsButton = CreateSettingsButton();
        Button friendsButton = CreateFriendsButton();
        Button chatButton = CreateChatButton();
        Button leaderboardButton = CreateLeaderboardButton();
        Panel requestsBadgePanel = CreateCountBadge(
            friendsPanelViewModel.Requests,
            requestsBinding,
            FriendsPillRightOffset);
        Panel unreadBadgePanel = CreateCountBadge(friendsPanelViewModel.Chat, unreadBinding, ChatPillRightOffset);
        Panel menuCardPanel = CreateMenuCard();
        MatchSearchPanel matchSearchPanel = CreateMatchSearchPanel();
        Button howToPlayButton = CreateHowToPlayButton();
        Label versionLabel = ViewFactory.CreateVersionLabel();
        FriendsPanel friendsPanel = CreateFriendsPanel(friendsPanelViewModel);
        LeaderboardPanel leaderboardPanel = CreateLeaderboardPanel();
        MatchHistoryPanel matchHistoryPanel = CreateMatchHistoryPanel();
        FriendRequestToast friendRequestToast = CreateRequestToast(friendsPanelViewModel.Requests);
        var returningToMatchOverlay = new ReturningToMatchOverlay(viewModel);
        var privateRoomPanel = new PrivateRoomPanel(_privateRoom);
        RoomNoticeStrip roomNoticeStrip = CreateRoomNotice();
        RoomNoticeStrip settingsNoticeStrip = CreateSettingsNotice();
        var settingsPanel = new SettingsPanel(_settings);
        AddChild(identityChipPanel);
        AddChild(settingsButton);
        AddChild(friendsButton);
        AddChild(chatButton);
        AddChild(leaderboardButton);
        AddChild(requestsBadgePanel);
        AddChild(unreadBadgePanel);
        AddChild(menuCardPanel);
        AddChild(privateRoomPanel);
        AddChild(matchSearchPanel);
        AddChild(howToPlayButton);
        AddChild(versionLabel);
        AddChild(friendsPanel);
        AddChild(leaderboardPanel);
        AddChild(matchHistoryPanel);
        AddChild(settingsPanel);
        AddChild(friendRequestToast);
        AddChild(roomNoticeStrip);
        AddChild(settingsNoticeStrip);
        AddChild(returningToMatchOverlay);
        var removeFriendDialogView = new RemoveFriendDialogView(friendsPanelViewModel.Actions);
        var presenceDialogView = new PresenceDialogView(matchSearchViewModel);
        AddDialog(removeFriendDialogView, friendsPanelViewModel.Actions, nameof(FriendActionsViewModel.IsDialogOpen));
        AddDialog(presenceDialogView, matchSearchViewModel, nameof(MatchSearchViewModel.IsPresenceDialogOpen));
        AddRoomDialogs();
        var playerCardView = new PlayerCardView(_playerCard, HandleHistoryClick);
        AddDialog(playerCardView, _playerCard, nameof(PlayerCardViewModel.IsOpen));
        AddSettingsDialogs();
        AddDialog(CreateOfflineBadge(), viewModel, nameof(MainMenuViewModel.IsOffline));
        AddChild(CreateInvitationToast());
    }

    public void ReceiveEscapeKey()
    {
        if (_settings.HasOpenDialog)
        {
            _settings.CloseOpenDialog();
            return;
        }

        if (_playerCard.IsOpen)
        {
            _playerCard.Close();
            return;
        }

        if (_settings.IsOpen)
        {
            _settings.Close();
            return;
        }

        if (_privateRoom.CloseOpenDialog())
        {
            return;
        }

        _friendsPanelViewModel.Close();
        _leaderboard.Close();
        _matchHistory.Close();
    }

    private RoomNoticeStrip CreateRoomNotice()
    {
        var binding = new NoticeBinding(
            nameof(PrivateRoomViewModel.NoticeText),
            nameof(PrivateRoomViewModel.HasNotice));
        return new RoomNoticeStrip(Palette.InfoSoft, binding, HandleRoomNoticeClose)
        {
            BindingContext = _privateRoom,
        };
    }

    private void HandleRoomNoticeClose(object? sender, EventArgs e)
    {
        _privateRoom.DismissNotice();
    }

    private RoomNoticeStrip CreateSettingsNotice()
    {
        var binding = new NoticeBinding(
            nameof(PrivateRoomViewModel.SettingsNoticeText),
            nameof(PrivateRoomViewModel.HasSettingsNotice));
        return new RoomNoticeStrip(Palette.WarningSoft, binding, HandleSettingsNoticeClose)
        {
            BindingContext = _privateRoom,
        };
    }

    private void HandleSettingsNoticeClose(object? sender, EventArgs e)
    {
        _privateRoom.DismissSettingsNotice();
    }

    private void AddRoomDialogs()
    {
        var settingsSheetView = new RoomSettingsSheetView(_privateRoom);
        var joinDialogView = new JoinRoomDialogView(_privateRoom);
        var kickDialogView = new KickPlayerDialogView(_privateRoom);
        AddDialog(settingsSheetView, _privateRoom.Sheet, nameof(RoomSettingsSheetViewModel.IsOpen));
        AddDialog(joinDialogView, _privateRoom.JoinDialog, nameof(JoinRoomDialogViewModel.IsOpen));
        AddDialog(kickDialogView, _privateRoom, nameof(PrivateRoomViewModel.IsKickDialogOpen));
    }

    private void AddSettingsDialogs()
    {
        TwoFactorSettingsViewModel twoFactor = _settings.TwoFactor;
        PasswordChangeViewModel passwordChange = _settings.PasswordChange;
        ProfileEditViewModel profileEdit = _settings.ProfileEdit;
        var twoFactorDialogView = new TwoFactorSettingsDialogView(twoFactor);
        var passwordChangeDialogView = new PasswordChangeDialogView(passwordChange);
        var profileEditDialogView = new ProfileEditDialogView(profileEdit);
        ChoiceDialogView discardDialogView = CreateProfileDiscardDialog(profileEdit);
        ChoiceDialogView logoutDialogView = CreateLogoutDialog();
        AddDialog(twoFactorDialogView, twoFactor, nameof(TwoFactorSettingsViewModel.IsDialogOpen));
        AddDialog(passwordChangeDialogView, passwordChange, nameof(PasswordChangeViewModel.IsOpen));
        AddDialog(profileEditDialogView, profileEdit, nameof(ProfileEditViewModel.IsOpen));
        AddDialog(discardDialogView, profileEdit, nameof(ProfileEditViewModel.IsDiscardDialogOpen));
        AddDialog(logoutDialogView, _settings, nameof(SettingsViewModel.IsLogoutDialogOpen));
    }

    private ChoiceDialogView CreateProfileDiscardDialog(ProfileEditViewModel profileEdit)
    {
        Label titleLabel = ViewFactory.CreateLabel(
            nameof(Strings.ProfileEditDiscardTitle),
            TextStyleCatalog.DialogTitle);
        Label messageLabel = ViewFactory.CreateLabel(
            nameof(Strings.ProfileEditDiscardMessage),
            TextStyleCatalog.DialogMessage,
            DialogMetrics.ContentWidth);
        var discardDialogView = new ChoiceDialogView(titleLabel, messageLabel)
        {
            BindingContext = profileEdit,
        };
        discardDialogView.AddChoice(
            nameof(Strings.ProfileEditKeepEditingButton),
            ButtonLookCatalog.Secondary,
            HandleKeepEditingClick);
        discardDialogView.AddChoice(
            nameof(Strings.ProfileEditDiscardButton),
            ButtonLookCatalog.Danger,
            HandleDiscardClick);
        return discardDialogView;
    }

    private void HandleKeepEditingClick(object? sender, EventArgs e)
    {
        _settings.ProfileEdit.KeepEditing();
    }

    private void HandleDiscardClick(object? sender, EventArgs e)
    {
        _settings.ProfileEdit.Discard();
    }

    private ChoiceDialogView CreateLogoutDialog()
    {
        Label titleLabel = ViewFactory.CreateLabel(
            nameof(Strings.SettingsLogoutDialogTitle),
            TextStyleCatalog.DialogTitle);
        Label messageLabel = ViewFactory.CreateLabel(
            nameof(Strings.SettingsLogoutDialogMessage),
            TextStyleCatalog.DialogMessage,
            DialogMetrics.ContentWidth);
        var logoutDialogView = new ChoiceDialogView(titleLabel, messageLabel)
        {
            BindingContext = _settings,
        };
        Button cancelButton = logoutDialogView.AddChoice(
            nameof(Strings.CommonCancelButton),
            ButtonLookCatalog.Secondary,
            HandleLogoutCancelClick);
        cancelButton.SetBinding(nameof(IsEnabled), nameof(SettingsViewModel.IsIdle));
        Button confirmButton = logoutDialogView.AddChoice(
            nameof(Strings.SettingsLogoutButton),
            ButtonLookCatalog.Danger,
            HandleLogoutConfirmClick);
        confirmButton.SetBinding(nameof(IsEnabled), nameof(SettingsViewModel.IsIdle));
        return logoutDialogView;
    }

    private void HandleLogoutCancelClick(object? sender, EventArgs e)
    {
        _settings.CancelLogOut();
    }

    private async void HandleLogoutConfirmClick(object? sender, EventArgs e)
    {
        try
        {
            await _settings.ConfirmLogOut();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The logout ended after the main menu was closed.", ex);
        }
    }

    private static ConnectionBadge CreateOfflineBadge()
    {
        Label[] lines =
        [
            ViewFactory.CreateLabel(nameof(Strings.LostConnectionTitle), TextStyleCatalog.BadgeTitle),
            ViewFactory.CreateLabel(nameof(Strings.LostConnectionDetail), TextStyleCatalog.BadgeDetail),
        ];
        var badge = new ConnectionBadge(IconCatalog.LostConnection, Palette.ErrorSoft, lines);
        badge.Anchor(Gum.Wireframe.Anchor.Center);
        return badge;
    }

    private Panel CreateIdentityChip()
    {
        var contentStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = ChipSpacing,
        };
        Panel avatarPanel = ShapeFactory.CreateAvatar(AvatarSize, Palette.IdentityAccent, AvatarRingWidth);
        StackPanel identityTextStackPanel = CreateIdentityText();
        contentStackPanel.AddChild(avatarPanel);
        contentStackPanel.AddChild(identityTextStackPanel);
        contentStackPanel.Anchor(Gum.Wireframe.Anchor.Left);
        contentStackPanel.X = ChipPaddingLeft;

        var chipPanel = new Panel
        {
            X = ScreenMetrics.MarginX,
            Y = ScreenMetrics.MarginY,
            Width = ChipPaddingRight,
            WidthUnits = DimensionUnitType.RelativeToChildren,
            Height = ChipHeight,
            HeightUnits = DimensionUnitType.Absolute,
        };
        chipPanel.AddChild(contentStackPanel);
        Button openCardButton = CreateChipCover();
        chipPanel.AddChild(openCardButton);

        RectangleRuntime surface = ShapeFactory.CreateRaisedSurface(ChipRadius, ChipShadowOffsetY, ChipShadowBlur);
        ShapeFactory.InsertBehindContent(chipPanel.Visual, surface);
        return chipPanel;
    }

    private Button CreateChipCover()
    {
        Button coverButton = ViewFactory.CreateUntranslatedButton(string.Empty, ChipHeight, ChipHeight);
        ShapeFactory.HideDefaultParts(coverButton);
        coverButton.Dock(Gum.Wireframe.Dock.Fill);
        coverButton.Click += HandleIdentityChipClick;
        return coverButton;
    }

    private async void HandleIdentityChipClick(object? sender, EventArgs e)
    {
        try
        {
            _friendsPanelViewModel.Close();
            _leaderboard.Close();
            _matchHistory.Close();
            _settings.Close();
            await _playerCard.Open();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The profile card could not be opened because the connection is closed.", ex);
        }
    }

    private static StackPanel CreateIdentityText()
    {
        Label nicknameLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(MainMenuViewModel.Nickname),
            TextStyleCatalog.IdentityName);
        Label modeLabel = ViewFactory.CreateLabel(nameof(Strings.MainMenuClassicMode), TextStyleCatalog.IdentityDetail);

        var textColumnStackPanel = new StackPanel
        {
            Spacing = IdentitySpacing,
        };
        textColumnStackPanel.AddChild(nicknameLabel);
        textColumnStackPanel.AddChild(modeLabel);
        ViewFactory.CenterVertically(textColumnStackPanel);
        return textColumnStackPanel;
    }

    private Button CreateSettingsButton()
    {
        Button button = CreateTopRightPill(nameof(Strings.MainMenuSettings), SettingsWidth, ScreenMetrics.MarginX);
        button.Click += HandleSettingsClick;
        return button;
    }

    private async void HandleSettingsClick(object? sender, EventArgs e)
    {
        try
        {
            _friendsPanelViewModel.Close();
            _leaderboard.Close();
            _matchHistory.Close();
            await _settings.Open();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The settings could not be opened because the connection is closed.", ex);
        }
    }

    private static Button CreateTopRightPill(string textKey, float width, float rightOffset)
    {
        Button button = CreatePillButton(textKey, width);
        button.Anchor(Gum.Wireframe.Anchor.TopRight);
        button.X = -rightOffset;
        button.Y = PillRowY;
        return button;
    }

    private static Button CreatePillButton(string textKey, float width)
    {
        Button button = ViewFactory.CreateButton(textKey, width, ScreenMetrics.MenuPillHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Pill);
        return button;
    }

    private Button CreateFriendsButton()
    {
        Button button = CreateTopRightPill(nameof(Strings.MainMenuFriends), FriendsPillWidth, FriendsPillRightOffset);
        button.Click += HandleFriendsClick;
        return button;
    }

    private void HandleFriendsClick(object? sender, EventArgs e)
    {
        ShowFriendsPanel(FriendsTab.Friends);
    }

    private void ShowFriendsPanel(FriendsTab tab)
    {
        _settings.Close();
        _leaderboard.Close();
        _matchHistory.Close();
        _friendsPanelViewModel.Open(tab);
    }

    private Button CreateChatButton()
    {
        Button button = CreateTopRightPill(nameof(Strings.MainMenuChat), ChatPillWidth, ChatPillRightOffset);
        button.Click += HandleChatClick;
        return button;
    }

    private void HandleChatClick(object? sender, EventArgs e)
    {
        ShowFriendsPanel(FriendsTab.Chat);
    }

    private Button CreateLeaderboardButton()
    {
        Button button = CreateTopRightPill(
            nameof(Strings.MainMenuLeaderboard),
            LeaderboardPillWidth,
            LeaderboardPillRightOffset);
        button.Click += HandleLeaderboardClick;
        return button;
    }

    private async void HandleLeaderboardClick(object? sender, EventArgs e)
    {
        try
        {
            _friendsPanelViewModel.Close();
            _settings.Close();
            _matchHistory.Close();
            await _leaderboard.Open();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The leaderboard could not be opened because the connection is closed.", ex);
        }
    }

    private static Panel CreateCountBadge(object bindingContext, BadgeBinding binding, float pillRightOffset)
    {
        var countBadge = new CountBadge(binding.TextProperty)
        {
            BindingContext = bindingContext,
        };
        countBadge.Anchor(Gum.Wireframe.Anchor.TopRight);
        float badgeX = -pillRightOffset + BadgeOverlap;
        countBadge.X = badgeX;
        countBadge.Y = PillRowY - BadgeOverlap;
        countBadge.SetBinding(nameof(IsVisible), binding.VisibilityProperty);
        return countBadge;
    }

    private Panel CreateMenuCard()
    {
        var contentStackPanel = new StackPanel
        {
            X = MenuCardPaddingX,
            Y = MenuCardPaddingTop,
            Width = MenuCardContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Spacing = MenuCardSpacing,
        };
        Panel brandPanel = CreateBrand();
        Button findMatchButton = CreateFindMatchButton();
        Label matchSearchStatusLabel = CreateMatchSearchStatus();
        Label privateMatchLabel = ViewFactory.CreateLabel(
            nameof(Strings.MainMenuPrivateMatch),
            TextStyleCatalog.SectionLabel);
        Panel privateMatchHeadingPanel = CreateCenteredRow(privateMatchLabel);
        StackPanel privateMatchButtonsStackPanel = CreatePrivateMatchButtons();
        contentStackPanel.AddChild(brandPanel);
        contentStackPanel.AddChild(findMatchButton);
        contentStackPanel.AddChild(matchSearchStatusLabel);
        contentStackPanel.AddChild(privateMatchHeadingPanel);
        contentStackPanel.AddChild(privateMatchButtonsStackPanel);

        var cardPanel = new Panel
        {
            Width = MenuCardWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Height = MenuCardPaddingBottom,
            HeightUnits = DimensionUnitType.RelativeToChildren,
        };
        cardPanel.Anchor(Gum.Wireframe.Anchor.Top);
        cardPanel.Y = MenuCardY;
        cardPanel.BindingContext = _privateRoom;
        cardPanel.SetBinding(nameof(IsVisible), nameof(PrivateRoomViewModel.IsMenuShown));
        cardPanel.AddChild(contentStackPanel);
        CardSkin.Apply(cardPanel.Visual);
        return cardPanel;
    }

    private static Panel CreateBrand()
    {
        var brandStackPanel = new StackPanel
        {
            Spacing = BrandSpacing,
        };
        Label appNameLabel = ViewFactory.CreateLabel(nameof(Strings.AppName), TextStyleCatalog.MenuTitle);
        Label taglineLabel = ViewFactory.CreateLabel(nameof(Strings.LoginTagline), TextStyleCatalog.MenuTagline);
        brandStackPanel.AddChild(appNameLabel);
        brandStackPanel.AddChild(taglineLabel);
        return CreateCenteredRow(brandStackPanel);
    }

    private static Panel CreateCenteredRow(FrameworkElement element)
    {
        ViewFactory.CenterHorizontally(element);

        var rowPanel = new Panel
        {
            Width = MenuCardContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            HeightUnits = DimensionUnitType.RelativeToChildren,
        };
        rowPanel.AddChild(element);
        return rowPanel;
    }

    private Button CreateFindMatchButton()
    {
        Button button = ViewFactory.CreateButton(string.Empty, MenuCardContentWidth, HeroHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Hero);
        button.BindingContext = _matchSearchViewModel;
        button.SetBinding(nameof(IsEnabled), nameof(MatchSearchViewModel.CanStartSearch));
        button.Click += HandleFindMatchClick;

        button.Visual.ExposeChildrenEvents = false;
        RectangleRuntime icon = ShapeFactory.CreateRounded(Palette.HeroIconFill, HeroIconRadius);
        icon.Anchor(Gum.Wireframe.Anchor.Left);
        icon.X = HeroPaddingX;
        icon.Width = HeroIconSize;
        icon.WidthUnits = DimensionUnitType.Absolute;
        icon.Height = HeroIconSize;
        icon.HeightUnits = DimensionUnitType.Absolute;
        button.AddChild(icon);

        var textColumnStackPanel = new StackPanel
        {
            X = HeroTextX,
            Spacing = HeroTextSpacing,
        };
        Label titleLabel = ViewFactory.CreateLabel(nameof(Strings.MainMenuFindMatch), TextStyleCatalog.HeroTitle);
        Label detailLabel = ViewFactory.CreateLabel(
            nameof(Strings.MainMenuFindMatchDetail),
            TextStyleCatalog.HeroDetail);
        textColumnStackPanel.AddChild(titleLabel);
        textColumnStackPanel.AddChild(detailLabel);
        ViewFactory.CenterVertically(textColumnStackPanel);
        button.AddChild(textColumnStackPanel);
        return button;
    }

    private async void HandleFindMatchClick(object? sender, EventArgs e)
    {
        try
        {
            await _matchSearchViewModel.StartSearch();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The match search could not be started because the connection is closed.", ex);
        }
    }

    private Label CreateMatchSearchStatus()
    {
        Label statusLabel = ViewFactory.CreateBoundLabel(
            nameof(MatchSearchViewModel.StatusKey),
            TextStyleCatalog.FieldError,
            MenuCardContentWidth);
        statusLabel.BindingContext = _matchSearchViewModel;
        statusLabel.SetBinding(nameof(IsVisible), nameof(MatchSearchViewModel.HasStatus));
        return statusLabel;
    }

    private StackPanel CreatePrivateMatchButtons()
    {
        var rowStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = PrivateButtonSpacing,
        };
        Button createRoomButton = CreatePrivateMatchButton(nameof(Strings.MainMenuCreateRoom));
        createRoomButton.Click += HandleCreateRoomClick;
        Button joinWithCodeButton = CreatePrivateMatchButton(nameof(Strings.MainMenuJoinWithCode));
        joinWithCodeButton.Click += HandleJoinWithCodeClick;
        rowStackPanel.AddChild(createRoomButton);
        rowStackPanel.AddChild(joinWithCodeButton);
        return rowStackPanel;
    }

    private Button CreatePrivateMatchButton(string textKey)
    {
        Button button = ViewFactory.CreateButton(textKey, PrivateButtonWidth, PrivateButtonHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Secondary);
        button.BindingContext = _matchSearchViewModel;
        button.SetBinding(nameof(IsEnabled), nameof(MatchSearchViewModel.CanStartSearch));
        return button;
    }

    private void HandleCreateRoomClick(object? sender, EventArgs e)
    {
        _privateRoom.OpenCreateSheet();
    }

    private void HandleJoinWithCodeClick(object? sender, EventArgs e)
    {
        _privateRoom.OpenJoinDialog();
    }

    private MatchSearchPanel CreateMatchSearchPanel()
    {
        var matchSearchPanel = new MatchSearchPanel(_matchSearchViewModel);
        matchSearchPanel.Anchor(Gum.Wireframe.Anchor.Bottom);
        matchSearchPanel.Y = -SearchPanelMarginY;
        return matchSearchPanel;
    }

    private static Button CreateHowToPlayButton()
    {
        Button button = CreatePillButton(nameof(Strings.MainMenuHowToPlay), HowToPlayWidth);
        button.Anchor(Gum.Wireframe.Anchor.BottomLeft);
        button.X = ScreenMetrics.MarginX;
        button.Y = -ScreenMetrics.MarginY;
        return button;
    }

    private static FriendsPanel CreateFriendsPanel(FriendsPanelViewModel friendsPanelViewModel)
    {
        var friendsPanel = new FriendsPanel(friendsPanelViewModel);
        friendsPanel.Anchor(Gum.Wireframe.Anchor.TopRight);
        friendsPanel.X = -ScreenMetrics.MarginX;
        friendsPanel.Y = SidePanelY;
        return friendsPanel;
    }

    private LeaderboardPanel CreateLeaderboardPanel()
    {
        var leaderboardPanel = new LeaderboardPanel(
            _leaderboard,
            _matchSearchViewModel,
            HandleLeaderboardAddFriendClick);
        leaderboardPanel.Anchor(Gum.Wireframe.Anchor.TopRight);
        leaderboardPanel.X = -ScreenMetrics.MarginX;
        leaderboardPanel.Y = SidePanelY;
        return leaderboardPanel;
    }

    private MatchHistoryPanel CreateMatchHistoryPanel()
    {
        var matchHistoryPanel = new MatchHistoryPanel(_matchHistory, _matchSearchViewModel);
        matchHistoryPanel.Anchor(Gum.Wireframe.Anchor.TopRight);
        matchHistoryPanel.X = -ScreenMetrics.MarginX;
        matchHistoryPanel.Y = SidePanelY;
        return matchHistoryPanel;
    }

    private async void HandleHistoryClick(object? sender, EventArgs e)
    {
        try
        {
            _playerCard.Close();
            _friendsPanelViewModel.Close();
            _leaderboard.Close();
            _settings.Close();
            await _matchHistory.Open();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The match history could not be opened because the connection is closed.", ex);
        }
    }

    private void HandleLeaderboardAddFriendClick(object? sender, EventArgs e)
    {
        ShowFriendsPanel(FriendsTab.Friends);
        _friendsPanelViewModel.OpenAddFriend();
    }

    private RoomInvitationToast CreateInvitationToast()
    {
        var invitationToast = new RoomInvitationToast(_privateRoom.Invitation);
        invitationToast.Anchor(Gum.Wireframe.Anchor.Top);
        invitationToast.Y = ScreenMetrics.MarginY + InvitationToastOffsetY;
        return invitationToast;
    }

    private static FriendRequestToast CreateRequestToast(FriendRequestsViewModel requests)
    {
        var friendRequestToast = new FriendRequestToast(requests);
        friendRequestToast.Anchor(Gum.Wireframe.Anchor.Top);
        friendRequestToast.Y = ScreenMetrics.MarginY;
        return friendRequestToast;
    }
}
