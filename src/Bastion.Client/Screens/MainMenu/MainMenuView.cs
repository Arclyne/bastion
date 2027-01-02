using System;
using System.Threading.Tasks;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Screens.MainMenu.Chat;
using Bastion.Client.Screens.MainMenu.Friends;
using Bastion.Client.Screens.MainMenu.Friends.Requests;
using Bastion.Client.Screens.MainMenu.Friends.Roster;
using Bastion.Client.Screens.MainMenu.History;
using Bastion.Client.Screens.MainMenu.HowToPlay;
using Bastion.Client.Screens.MainMenu.Leaderboard;
using Bastion.Client.Screens.MainMenu.Profile;
using Bastion.Client.Screens.MainMenu.Rooms;
using Bastion.Client.Screens.MainMenu.Rooms.Invitations;
using Bastion.Client.Screens.MainMenu.Rooms.Settings;
using Bastion.Client.Screens.MainMenu.Security;
using Bastion.Client.Screens.MainMenu.Settings;
using Bastion.Client.Screens.Reports;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using log4net;
using Microsoft.Xna.Framework.Graphics;
using RenderingLibrary.Graphics;

namespace Bastion.Client.Screens.MainMenu;

public sealed class MainMenuView : ScreenView, IDismissibleScreen, IAcceptingScreen
{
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
    private const float PrivateButtonWidth = (MenuCardContentWidth - PrivateButtonSpacing) / PrivateButtonsPerRow;
    private const float PrivateButtonHeight = 52;
    private const float PrivateButtonSpacing = 14;
    private const int PrivateButtonsPerRow = 2;
    private const float IconPillSize = ScreenMetrics.MenuPillHeight;
    private const float IconPillCenterOffset = IconPillSize / IconPillCenterDivisor;
    private const float IconPillCenterDivisor = 2;
    private const float HintGapY = 6;
    private const float FriendsPillRightOffset = ScreenMetrics.MarginX + IconPillSize + ScreenMetrics.MenuPillSpacing;
    private const float ChatPillRightOffset = FriendsPillRightOffset + IconPillSize + ScreenMetrics.MenuPillSpacing;
    private const float LeaderboardPillRightOffset = ChatPillRightOffset + IconPillSize + ScreenMetrics.MenuPillSpacing;
    private const float PillRowY = ScreenMetrics.MarginY + SettingsOffsetY;
    private const float SidePanelGapY = 12;
    private const float InvitationToastOffsetY = 76;
    private const float SidePanelY = PillRowY + ScreenMetrics.MenuPillHeight + SidePanelGapY;
    private const float BadgeOverlap = 8;
    private const float SearchPanelMarginY = 44;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(MainMenuView));

    private readonly MainMenuViewModel _viewModel;
    private readonly FriendsPanelViewModel _friendsPanelViewModel;
    private readonly MatchSearchViewModel _matchSearchViewModel;
    private readonly PrivateRoomViewModel _privateRoom;
    private readonly SettingsViewModel _settings;
    private readonly LeaderboardViewModel _leaderboard;
    private readonly PlayerCardViewModel _playerCard;
    private readonly MatchHistoryViewModel _matchHistory;
    private readonly ReportDialogViewModel _reportDialog;
    private readonly OwnAvatarViewModel _ownAvatar;
    private readonly HowToPlayViewModel _howToPlay;
    private readonly Panel _identityChipPanel;
    private readonly StackPanel _menuOptionsStackPanel;

    public MainMenuView(
        MainMenuViewModel viewModel,
        FriendsPanelViewModel friendsPanelViewModel,
        MatchSearchViewModel matchSearchViewModel,
        PrivateRoomViewModel privateRoomViewModel,
        SettingsViewModel settingsViewModel,
        LeaderboardViewModel leaderboardViewModel,
        PlayerCardViewModel playerCardViewModel,
        MatchHistoryViewModel matchHistoryViewModel,
        ReportDialogViewModel reportDialogViewModel,
        OwnAvatarViewModel ownAvatarViewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(friendsPanelViewModel);
        ArgumentNullException.ThrowIfNull(matchSearchViewModel);
        ArgumentNullException.ThrowIfNull(privateRoomViewModel);
        ArgumentNullException.ThrowIfNull(settingsViewModel);
        ArgumentNullException.ThrowIfNull(leaderboardViewModel);
        ArgumentNullException.ThrowIfNull(playerCardViewModel);
        ArgumentNullException.ThrowIfNull(matchHistoryViewModel);
        ArgumentNullException.ThrowIfNull(reportDialogViewModel);
        ArgumentNullException.ThrowIfNull(ownAvatarViewModel);

        _viewModel = viewModel;
        _friendsPanelViewModel = friendsPanelViewModel;
        _matchSearchViewModel = matchSearchViewModel;
        _privateRoom = privateRoomViewModel;
        _settings = settingsViewModel;
        _leaderboard = leaderboardViewModel;
        _playerCard = playerCardViewModel;
        _matchHistory = matchHistoryViewModel;
        _reportDialog = reportDialogViewModel;
        _ownAvatar = ownAvatarViewModel;
        _howToPlay = viewModel.HowToPlay;
        BindingContext = viewModel;
        MenuBackdrop.Apply(Visual);
        AvatarView ownAvatarView = CreateOwnAvatar();
        _identityChipPanel = CreateIdentityChip(ownAvatarView);
        _menuOptionsStackPanel = CreateMenuOptions();
        AddSharedControls();
        if (viewModel.IsGuest)
        {
            AddGuestControls();
        }
        else
        {
            AddRegisteredControls();
        }

        AddSharedOverlays();
    }

    public override SceneBackdrop Backdrop => SceneBackdrop.MainMenu;

    public void DismissTopmost()
    {
        if (_viewModel.IsOffline || HandleMatchSearchEscape())
        {
            return;
        }

        if (_howToPlay.IsOpen)
        {
            _howToPlay.GoBack();
            return;
        }

        if (_reportDialog.IsOpen)
        {
            _reportDialog.Close();
            return;
        }

        if (_settings.HasOpenDialog)
        {
            _settings.CloseOpenDialog();
            return;
        }

        if (_friendsPanelViewModel.Actions.IsDialogOpen)
        {
            _friendsPanelViewModel.Actions.CloseAll();
            return;
        }

        if (CloseProfileDialog())
        {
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

    public Task AcceptTopmost()
    {
        if (_viewModel.IsOffline)
        {
            return Task.CompletedTask;
        }

        if (_matchSearchViewModel.IsPresenceDialogOpen)
        {
            return _matchSearchViewModel.ConfirmPresence();
        }

        if (_viewModel.IsOngoingMatchDialogOpen)
        {
            return _viewModel.ReturnFromMenu();
        }

        if (_privateRoom.HasOpenDialog)
        {
            return _privateRoom.AcceptOpenDialog();
        }

        return _matchSearchViewModel.ConfirmChoice();
    }

    private bool CloseProfileDialog()
    {
        if (_playerCard.LinkDialog.IsOpen)
        {
            _playerCard.LinkDialog.Close();
            return true;
        }

        if (_playerCard.IsOpen)
        {
            _playerCard.Close();
            return true;
        }

        if (_matchHistory.RivalPicker.IsOpen)
        {
            _matchHistory.RivalPicker.Close();
            return true;
        }

        return false;
    }

    private bool HandleMatchSearchEscape()
    {
        if (_matchSearchViewModel.IsPresenceDialogOpen)
        {
            return true;
        }

        if (_viewModel.IsOngoingMatchDialogOpen)
        {
            _viewModel.CloseOngoingMatchDialog();
            return true;
        }

        if (_matchSearchViewModel.Sheet.IsOpen)
        {
            _matchSearchViewModel.Sheet.Close();
            return true;
        }

        return false;
    }

    private AvatarView CreateOwnAvatar()
    {
        var ownAvatarView = new AvatarView(AvatarSize, Palette.IdentityAccent, AvatarRingWidth)
        {
            BindingContext = _ownAvatar,
        };
        ownAvatarView.SetBinding(nameof(AvatarView.IconId), nameof(OwnAvatarViewModel.IconId));
        ownAvatarView.SetBinding(nameof(AvatarView.Photo), nameof(OwnAvatarViewModel.PhotoBytes));
        return ownAvatarView;
    }


    private static Panel CreateIdentityChip(AvatarView ownAvatarView)
    {
        var contentStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = ChipSpacing,
        };
        StackPanel identityTextStackPanel = CreateIdentityText();
        contentStackPanel.AddChild(ownAvatarView);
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

        RectangleRuntime surface = ShapeFactory.CreateRaisedSurface(ChipRadius, ChipShadowOffsetY, ChipShadowBlur);
        ShapeFactory.InsertBehindContent(chipPanel.Visual, surface);
        return chipPanel;
    }

    private static StackPanel CreateIdentityText()
    {
        Label nicknameLabel = ViewFactory.CreateBoundPlayerNameLabel(
            nameof(MainMenuViewModel.Nickname),
            TextStyleCatalog.IdentityName);
        Label detailLabel = ViewFactory.CreateLabel(string.Empty, TextStyleCatalog.IdentityDetail);
        detailLabel.SetBinding(nameof(Label.Text), nameof(MainMenuViewModel.IdentityDetailKey));

        var textColumnStackPanel = new StackPanel
        {
            Spacing = IdentitySpacing,
        };
        textColumnStackPanel.AddChild(nicknameLabel);
        textColumnStackPanel.AddChild(detailLabel);
        ViewFactory.CenterVertically(textColumnStackPanel);
        return textColumnStackPanel;
    }

    private static StackPanel CreateMenuOptions()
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
        contentStackPanel.AddChild(brandPanel);
        return contentStackPanel;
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

    private void AddSharedControls()
    {
        var ongoingMatchCard = new OngoingMatchCard(_viewModel, MenuCardContentWidth, HandleReturnToMatchClick);
        _menuOptionsStackPanel.AddChild(ongoingMatchCard);
        Panel menuCardPanel = CreateMenuCard();
        var privateRoomPanel = new PrivateRoomPanel(_privateRoom, _reportDialog);
        Button howToPlayButton = CreateHowToPlayButton();
        Label versionLabel = ViewFactory.CreateVersionLabel();
        AddChild(_identityChipPanel);
        AddChild(menuCardPanel);
        AddChild(privateRoomPanel);
        AddChild(howToPlayButton);
        AddChild(versionLabel);
        AddRoomDialogs();
        var howToPlayPanel = new HowToPlayPanel(_howToPlay);
        AddDialog(howToPlayPanel, _howToPlay, nameof(HowToPlayViewModel.IsOpen));
    }

    private Panel CreateMenuCard()
    {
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
        cardPanel.AddChild(_menuOptionsStackPanel);
        CardSkin.Apply(cardPanel.Visual);
        return cardPanel;
    }

    private Button CreateHowToPlayButton()
    {
        Button button = CreatePillButton(nameof(Strings.MainMenuHowToPlay), HowToPlayWidth);
        button.Anchor(Gum.Wireframe.Anchor.BottomLeft);
        button.X = ScreenMetrics.MarginX;
        button.Y = -ScreenMetrics.MarginY;
        button.Click += HandleHowToPlayClick;
        return button;
    }

    private void HandleHowToPlayClick(object? sender, EventArgs e)
    {
        _howToPlay.Open();
    }

    private static Button CreatePillButton(string textKey, float width)
    {
        Button button = ViewFactory.CreateButton(textKey, width, ScreenMetrics.MenuPillHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Pill);
        return button;
    }

    private void AddRoomDialogs()
    {
        var settingsSheetView = new RoomSettingsSheetView(_privateRoom);
        var joinDialogView = new JoinRoomDialogView(_privateRoom);
        var kickDialogView = new KickPlayerDialogView(_privateRoom);
        AddFieldlessDialog(settingsSheetView, _privateRoom.Sheet, nameof(RoomSettingsSheetViewModel.IsOpen));
        AddDialog(joinDialogView, _privateRoom.JoinDialog, nameof(JoinRoomDialogViewModel.IsOpen));
        AddFieldlessDialog(kickDialogView, _privateRoom, nameof(PrivateRoomViewModel.IsKickDialogOpen));
        var reportDialogView = new ReportDialogView(_reportDialog);
        AddDialog(reportDialogView, _reportDialog, nameof(ReportDialogViewModel.IsOpen));
    }

    private void AddGuestControls()
    {
        Panel privateMatchHeadingPanel = CreatePrivateMatchHeading();
        Button joinWithCodeButton = CreateJoinWithCodeButton(MenuCardContentWidth);
        Label accountHintLabel = ViewFactory.CreateLabel(
            nameof(Strings.MainMenuGuestHint),
            TextStyleCatalog.Hint,
            MenuCardContentWidth);
        Button exitButton = CreateExitButton();
        ChoiceDialogView exitDialogView = CreateLogoutDialog(
            nameof(Strings.GuestExitTitle),
            nameof(Strings.GuestExitMessage),
            nameof(Strings.CommonExitButton));
        _menuOptionsStackPanel.AddChild(privateMatchHeadingPanel);
        _menuOptionsStackPanel.AddChild(joinWithCodeButton);
        _menuOptionsStackPanel.AddChild(accountHintLabel);
        AddChild(exitButton);
        AddDialog(exitDialogView, _settings, nameof(SettingsViewModel.IsLogoutDialogOpen));
    }

    private static Panel CreatePrivateMatchHeading()
    {
        Label privateMatchLabel = ViewFactory.CreateLabel(
            nameof(Strings.MainMenuPrivateMatch),
            TextStyleCatalog.SectionLabel);
        return CreateCenteredRow(privateMatchLabel);
    }

    private Button CreateJoinWithCodeButton(float width)
    {
        Button button = CreatePrivateMatchButton(nameof(Strings.MainMenuJoinWithCode), width);
        button.Click += HandleJoinWithCodeClick;
        return button;
    }

    private Button CreatePrivateMatchButton(string textKey, float width)
    {
        Button button = ViewFactory.CreateButton(textKey, width, PrivateButtonHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Secondary);
        button.BindingContext = _matchSearchViewModel;
        button.SetBinding(nameof(IsEnabled), nameof(MatchSearchViewModel.CanStartSearch));
        return button;
    }

    private void HandleJoinWithCodeClick(object? sender, EventArgs e)
    {
        _privateRoom.OpenJoinDialog();
    }

    private Button CreateExitButton()
    {
        Button button = CreateTopRightPill(
            nameof(Strings.CommonExitButton),
            ScreenMetrics.ExitPillWidth,
            ScreenMetrics.MarginX);
        button.Click += HandleExitClick;
        return button;
    }

    private static Button CreateTopRightPill(string textKey, float width, float rightOffset)
    {
        Button button = CreatePillButton(textKey, width);
        button.Anchor(Gum.Wireframe.Anchor.TopRight);
        button.X = -rightOffset;
        button.Y = PillRowY;
        return button;
    }

    private void HandleExitClick(object? sender, EventArgs e)
    {
        _settings.AskToLogOut();
    }

    private ChoiceDialogView CreateLogoutDialog(string titleKey, string messageKey, string confirmKey)
    {
        Label titleLabel = ViewFactory.CreateLabel(titleKey, TextStyleCatalog.DialogTitle);
        Label messageLabel = ViewFactory.CreateLabel(
            messageKey,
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
            confirmKey,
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

    private void AddRegisteredControls()
    {
        Button openCardButton = CreateChipCover();
        _identityChipPanel.AddChild(openCardButton);
        AddRegisteredMenuOptions();
        IconPillButton[] pillButtons = AddRegisteredPills();
        AddRegisteredPanels();
        AddPillHints(pillButtons);
        AddRegisteredDialogs();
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

    private void AddRegisteredMenuOptions()
    {
        Button findMatchButton = CreateFindMatchButton();
        Label matchSearchStatusLabel = CreateMatchSearchStatus();
        Panel privateMatchHeadingPanel = CreatePrivateMatchHeading();
        StackPanel privateMatchButtonsStackPanel = CreatePrivateMatchButtons();
        _menuOptionsStackPanel.AddChild(findMatchButton);
        _menuOptionsStackPanel.AddChild(matchSearchStatusLabel);
        _menuOptionsStackPanel.AddChild(privateMatchHeadingPanel);
        _menuOptionsStackPanel.AddChild(privateMatchButtonsStackPanel);
    }

    private FindMatchButton CreateFindMatchButton()
    {
        var button = new FindMatchButton(_matchSearchViewModel, MenuCardContentWidth);
        button.Click += HandleFindMatchClick;
        return button;
    }

    private void HandleFindMatchClick(object? sender, EventArgs e)
    {
        _matchSearchViewModel.OpenChoice();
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
        Button createRoomButton = CreatePrivateMatchButton(nameof(Strings.MainMenuCreateRoom), PrivateButtonWidth);
        createRoomButton.Click += HandleCreateRoomClick;
        Button joinWithCodeButton = CreateJoinWithCodeButton(PrivateButtonWidth);
        rowStackPanel.AddChild(createRoomButton);
        rowStackPanel.AddChild(joinWithCodeButton);
        return rowStackPanel;
    }

    private void HandleCreateRoomClick(object? sender, EventArgs e)
    {
        _privateRoom.OpenCreateSheet();
    }

    private IconPillButton[] AddRegisteredPills()
    {
        IconPillButton settingsButton = CreateSettingsButton();
        IconPillButton friendsButton = CreateFriendsButton();
        IconPillButton chatButton = CreateChatButton();
        IconPillButton leaderboardButton = CreateLeaderboardButton();
        CountBadge requestsBadge = CreateRequestsBadge();
        CountBadge unreadBadge = CreateUnreadBadge();
        AddChild(settingsButton);
        AddChild(friendsButton);
        AddChild(chatButton);
        AddChild(leaderboardButton);
        AddChild(requestsBadge);
        AddChild(unreadBadge);
        return [settingsButton, friendsButton, chatButton, leaderboardButton];
    }

    private void AddPillHints(IconPillButton[] pillButtons)
    {
        foreach (IconPillButton pillButton in pillButtons)
        {
            AddChild(pillButton.Hint);
        }
    }

    private static IconPillButton CreateTopRightIconPill(Texture2D icon, string hintKey, float rightOffset)
    {
        var button = new IconPillButton(icon, hintKey, IconPillSize);
        button.Anchor(Gum.Wireframe.Anchor.TopRight);
        button.X = -rightOffset;
        button.Y = PillRowY;
        PlaceHint(button.Hint, rightOffset);
        return button;
    }

    private static void PlaceHint(HoverHint hint, float pillRightOffset)
    {
        hint.Anchor(Gum.Wireframe.Anchor.TopRight);
        hint.XOrigin = HorizontalAlignment.Center;
        hint.X = -(pillRightOffset + IconPillCenterOffset);
        hint.Y = PillRowY + IconPillSize + HintGapY;
    }

    private IconPillButton CreateSettingsButton()
    {
        IconPillButton button = CreateTopRightIconPill(
            IconCatalog.Settings,
            nameof(Strings.MainMenuSettings),
            ScreenMetrics.MarginX);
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

    private IconPillButton CreateFriendsButton()
    {
        IconPillButton button = CreateTopRightIconPill(
            IconCatalog.Friends,
            nameof(Strings.MainMenuFriends),
            FriendsPillRightOffset);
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

    private IconPillButton CreateChatButton()
    {
        IconPillButton button = CreateTopRightIconPill(
            IconCatalog.Chat,
            nameof(Strings.MainMenuChat),
            ChatPillRightOffset);
        button.Click += HandleChatClick;
        return button;
    }

    private void HandleChatClick(object? sender, EventArgs e)
    {
        ShowFriendsPanel(FriendsTab.Chat);
    }

    private IconPillButton CreateLeaderboardButton()
    {
        IconPillButton button = CreateTopRightIconPill(
            IconCatalog.Leaderboard,
            nameof(Strings.MainMenuLeaderboard),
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

    private CountBadge CreateRequestsBadge()
    {
        var requestsBadge = new CountBadge(
            nameof(FriendRequestsViewModel.PendingCountText),
            nameof(FriendRequestsViewModel.HasPending))
        {
            BindingContext = _friendsPanelViewModel.Requests,
        };
        PlaceOnPill(requestsBadge, FriendsPillRightOffset);
        return requestsBadge;
    }

    private static void PlaceOnPill(CountBadge countBadge, float pillRightOffset)
    {
        countBadge.Anchor(Gum.Wireframe.Anchor.TopRight);
        float badgeX = -pillRightOffset + BadgeOverlap;
        countBadge.X = badgeX;
        countBadge.Y = PillRowY - BadgeOverlap;
    }

    private CountBadge CreateUnreadBadge()
    {
        var unreadBadge = new CountBadge(nameof(ChatTabViewModel.UnreadText), nameof(ChatTabViewModel.HasUnread))
        {
            BindingContext = _friendsPanelViewModel.Chat,
        };
        PlaceOnPill(unreadBadge, ChatPillRightOffset);
        return unreadBadge;
    }

    private void AddRegisteredPanels()
    {
        MatchSearchPanel matchSearchPanel = CreateMatchSearchPanel();
        FriendsPanel friendsPanel = CreateFriendsPanel();
        LeaderboardPanel leaderboardPanel = CreateLeaderboardPanel();
        MatchHistoryPanel matchHistoryPanel = CreateMatchHistoryPanel();
        var settingsPanel = new SettingsPanel(_settings, _ownAvatar);
        FriendRequestToast friendRequestToast = CreateRequestToast(_friendsPanelViewModel.Requests);
        AddChild(matchSearchPanel);
        AddChild(friendsPanel);
        AddChild(leaderboardPanel);
        AddChild(matchHistoryPanel);
        AddChild(settingsPanel);
        AddChild(friendRequestToast);
    }

    private MatchSearchPanel CreateMatchSearchPanel()
    {
        var matchSearchPanel = new MatchSearchPanel(_matchSearchViewModel);
        matchSearchPanel.Anchor(Gum.Wireframe.Anchor.BottomRight);
        matchSearchPanel.X = -ScreenMetrics.MarginX;
        matchSearchPanel.Y = -SearchPanelMarginY;
        return matchSearchPanel;
    }

    private FriendsPanel CreateFriendsPanel()
    {
        var friendsPanel = new FriendsPanel(_friendsPanelViewModel, _reportDialog);
        friendsPanel.Anchor(Gum.Wireframe.Anchor.TopRight);
        friendsPanel.X = -ScreenMetrics.MarginX;
        friendsPanel.Y = SidePanelY;
        return friendsPanel;
    }

    private LeaderboardPanel CreateLeaderboardPanel()
    {
        var leaderboardPanel = new LeaderboardPanel(
            _leaderboard,
            HandleLeaderboardAddFriendClick);
        leaderboardPanel.Anchor(Gum.Wireframe.Anchor.TopRight);
        leaderboardPanel.X = -ScreenMetrics.MarginX;
        leaderboardPanel.Y = SidePanelY;
        return leaderboardPanel;
    }

    private void HandleLeaderboardAddFriendClick(object? sender, EventArgs e)
    {
        ShowFriendsPanel(FriendsTab.Friends);
        _friendsPanelViewModel.OpenAddFriend();
    }

    private MatchHistoryPanel CreateMatchHistoryPanel()
    {
        var matchHistoryPanel = new MatchHistoryPanel(_matchHistory, _matchSearchViewModel);
        matchHistoryPanel.Anchor(Gum.Wireframe.Anchor.TopRight);
        matchHistoryPanel.X = -ScreenMetrics.MarginX;
        matchHistoryPanel.Y = SidePanelY;
        return matchHistoryPanel;
    }

    private static FriendRequestToast CreateRequestToast(FriendRequestsViewModel requests)
    {
        var friendRequestToast = new FriendRequestToast(requests);
        friendRequestToast.Anchor(Gum.Wireframe.Anchor.Top);
        friendRequestToast.Y = ScreenMetrics.MarginY;
        return friendRequestToast;
    }

    private void AddRegisteredDialogs()
    {
        FriendActionsViewModel friendActions = _friendsPanelViewModel.Actions;
        var removeFriendDialogView = new RemoveFriendDialogView(friendActions);
        var presenceDialogView = new PresenceDialogView(_matchSearchViewModel);
        var searchChoiceSheetView = new SearchChoiceSheetView(_matchSearchViewModel);
        var playerCardView = new PlayerCardView(_playerCard, _reportDialog, HandleHistoryClick);
        var openLinkDialogView = new OpenLinkDialogView(_playerCard.LinkDialog);
        var rivalPickerView = new RivalPickerView(_matchHistory.RivalPicker);
        friendActions.ProfileRequested += HandleProfileRequested;
        friendActions.FriendRemoved += HandleFriendRemoved;
        _friendsPanelViewModel.FriendshipNoticed += HandleFriendshipNoticed;
        _viewModel.Reconnected += HandleReconnected;
        _leaderboard.ProfileRequested += HandleProfileRequested;
        _matchHistory.RivalPicker.ProfileRequested += HandleProfileRequested;
        _playerCard.Actions.RemovalRequested += HandleCardRemovalRequested;
        _playerCard.Actions.FriendshipChanged += HandleCardFriendshipChanged;
        AddFieldlessDialog(
            searchChoiceSheetView,
            _matchSearchViewModel.Sheet,
            nameof(SearchChoiceSheetViewModel.IsOpen));
        AddDialog(rivalPickerView, _matchHistory.RivalPicker, nameof(RivalPickerViewModel.IsOpen));
        AddDialog(playerCardView, _playerCard, nameof(PlayerCardViewModel.IsOpen));
        AddDialog(openLinkDialogView, _playerCard.LinkDialog, nameof(OpenLinkDialogViewModel.IsOpen));
        AddDialog(removeFriendDialogView, friendActions, nameof(FriendActionsViewModel.IsDialogOpen));
        AddFieldlessDialog(
            presenceDialogView,
            _matchSearchViewModel,
            nameof(MatchSearchViewModel.IsPresenceDialogOpen));
        var ongoingMatchDialogView = new OngoingMatchDialogView(_viewModel, HandleReturnToMatchClick);
        AddFieldlessDialog(ongoingMatchDialogView, _viewModel, nameof(MainMenuViewModel.IsOngoingMatchDialogOpen));
        AddSettingsDialogs();
    }

    private async void HandleProfileRequested(object? sender, ProfileRequestedEventArgs e)
    {
        try
        {
            await _playerCard.OpenFor(e.Nickname);
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The profile card could not be opened because the connection is closed.", ex);
        }
    }

    private async void HandleFriendRemoved(object? sender, FriendRemovedEventArgs e)
    {
        try
        {
            _playerCard.Actions.EndFriendship(e.FriendCode);
            await _playerCard.Reload();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The profile card could not be reloaded because the connection is closed.", ex);
        }
    }

    private async void HandleFriendshipNoticed(object? sender, FriendshipNoticedEventArgs e)
    {
        try
        {
            await _playerCard.ReloadIfShowing(e.Player.Nickname);
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The profile card could not be reloaded because the connection is closed.", ex);
        }
    }

    private async void HandleReconnected(object? sender, EventArgs e)
    {
        try
        {
            _friendsPanelViewModel.ReloadFriendsAndRequests();
            await _playerCard.Reload();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The profile card could not be reloaded because the connection is closed.", ex);
        }
    }

    private void HandleCardFriendshipChanged(object? sender, EventArgs e)
    {
        _friendsPanelViewModel.ReloadFriendsAndRequests();
    }

    private void HandleCardRemovalRequested(object? sender, FriendRemovalRequestedEventArgs e)
    {
        _friendsPanelViewModel.Actions.OpenRemoval(e.Friend);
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

    private void AddSettingsDialogs()
    {
        TwoFactorSettingsViewModel twoFactor = _settings.TwoFactor;
        PasswordChangeViewModel passwordChange = _settings.PasswordChange;
        ProfileEditViewModel profileEdit = _settings.ProfileEdit;
        var twoFactorDialogView = new TwoFactorSettingsDialogView(twoFactor);
        var passwordChangeDialogView = new PasswordChangeDialogView(passwordChange);
        var profileEditDialogView = new ProfileEditDialogView(profileEdit);
        ChoiceDialogView discardDialogView = CreateProfileDiscardDialog(profileEdit);
        ChoiceDialogView logoutDialogView = CreateLogoutDialog(
            nameof(Strings.SettingsLogoutDialogTitle),
            nameof(Strings.SettingsLogoutDialogMessage),
            nameof(Strings.SettingsLogoutButton));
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

    private void AddSharedOverlays()
    {
        RoomNoticeStrip roomNoticeStrip = CreateRoomNotice();
        RoomNoticeStrip settingsNoticeStrip = CreateSettingsNotice();
        RoomNoticeStrip matchNoticeStrip = CreateMatchNotice();
        var returningToMatchOverlay = new ReturningToMatchOverlay(_viewModel);
        AddChild(roomNoticeStrip);
        AddChild(settingsNoticeStrip);
        AddChild(matchNoticeStrip);
        AddChild(returningToMatchOverlay);
        AddFieldlessDialog(CreateOfflineBadge(), _viewModel, nameof(MainMenuViewModel.IsOffline));
        AddChild(CreateInvitationToast());
    }

    private RoomNoticeStrip CreateRoomNotice()
    {
        return new RoomNoticeStrip(
            Palette.InfoSoft,
            nameof(PrivateRoomViewModel.NoticeText),
            nameof(PrivateRoomViewModel.HasNotice),
            HandleRoomNoticeClose)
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
        return new RoomNoticeStrip(
            Palette.WarningSoft,
            nameof(PrivateRoomViewModel.SettingsNoticeText),
            nameof(PrivateRoomViewModel.HasSettingsNotice),
            HandleSettingsNoticeClose)
        {
            BindingContext = _privateRoom,
        };
    }

    private void HandleSettingsNoticeClose(object? sender, EventArgs e)
    {
        _privateRoom.DismissSettingsNotice();
    }

    private RoomNoticeStrip CreateMatchNotice()
    {
        return new RoomNoticeStrip(
            Palette.InfoSoft,
            nameof(MainMenuViewModel.NoticeText),
            nameof(MainMenuViewModel.HasNotice),
            HandleMatchNoticeClose)
        {
            BindingContext = _viewModel,
        };
    }

    private async void HandleReturnToMatchClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.ReturnFromMenu();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The match in progress could not be opened because the connection is closed.", ex);
        }
    }

    private void HandleMatchNoticeClose(object? sender, EventArgs e)
    {
        _viewModel.DismissNotice();
    }

    private ConnectionBadge CreateOfflineBadge()
    {
        Label[] lines =
        [
            ViewFactory.CreateLabel(nameof(Strings.LostConnectionTitle), TextStyleCatalog.BadgeTitle),
            ViewFactory.CreateLabel(nameof(Strings.LostConnectionDetail), TextStyleCatalog.BadgeDetail),
        ];
        var badge = new ConnectionBadge(IconCatalog.LostConnection, Palette.ErrorSoft, lines);
        badge.AddFooter(new LeaveSessionFooter(_viewModel));
        badge.Anchor(Gum.Wireframe.Anchor.Center);
        return badge;
    }

    private RoomInvitationToast CreateInvitationToast()
    {
        var invitationToast = new RoomInvitationToast(_privateRoom.Invitation);
        invitationToast.Anchor(Gum.Wireframe.Anchor.Top);
        invitationToast.Y = ScreenMetrics.MarginY + InvitationToastOffsetY;
        return invitationToast;
    }
}
