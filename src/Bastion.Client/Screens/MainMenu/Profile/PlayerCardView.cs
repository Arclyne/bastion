using System;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Screens.Reports;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Forms.DefaultVisuals.V3;
using Gum.GueDeriving;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Profile;

public sealed class PlayerCardView : DialogCard
{
    private const float CardWidth = 560;
    private const float ContentWidth = CardWidth - (DialogMetrics.PaddingX * HorizontalSideCount);
    private const float AvatarSize = 76;
    private const float AvatarRingWidth = 4;
    private const float HeaderSpacing = 16;
    private const float CloseButtonSize = 40;
    private const float NicknameWidth =
        ContentWidth - AvatarSize - CloseButtonSize - (HeaderSpacing * HeaderGapCount);
    private const int HeaderGapCount = 2;
    private const int NicknameLines = 1;
    private const float ChipHeight = 26;
    private const float ChipPaddingX = 13;
    private const float ChipRadius = 13;
    private const float ChipBorderWidth = 1.8f;
    private const float ChipSpacing = 6;
    private const float ChipIconSize = 16;
    private const float ChipIconSpacing = 6;
    private const float TileSpacing = 10;
    private const int TilesPerRow = 3;
    private const int TileGapsPerRow = TilesPerRow - OneTile;
    private const int OneTile = 1;
    private const float TileWidth = (ContentWidth - (TileSpacing * TileGapsPerRow)) / TilesPerRow;
    private const float TilePaddingX = 12;
    private const float TilePaddingY = 10;
    private const float TileTextWidth = TileWidth - (TilePaddingX * HorizontalSideCount);
    private const float TileTextSpacing = 6;
    private const float TileRadius = 14;
    private const float SurfaceBorderWidth = 1.5f;
    private const float NotePaddingX = 18;
    private const float NotePaddingY = 16;
    private const float NoteTextWidth = ContentWidth - (NotePaddingX * HorizontalSideCount);
    private const float NoteTextSpacing = 10;
    private const float NoteRadius = 18;
    private const float EditButtonWidth = 180;
    private const float HistoryButtonWidth = 150;
    private const float RetryButtonWidth = 150;
    private const float OtherActionButtonWidth = 158;
    private const float SharedSectionSpacing = 8;
    private const float SharedRowSpacing = 10;
    private const float SharedMatchSpacing = 2;
    private const float SharedResultWidth = 150;
    private const float ActionSpacing = 10;
    private const float FitToChildren = 0;
    private const int HorizontalSideCount = 2;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(PlayerCardView));

    private readonly PlayerCardViewModel _viewModel;
    private readonly ReportDialogViewModel _reportDialog;

    public PlayerCardView(
        PlayerCardViewModel viewModel,
        ReportDialogViewModel reportDialog,
        EventHandler handleHistoryClick)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(reportDialog);
        ArgumentNullException.ThrowIfNull(handleHistoryClick);

        _viewModel = viewModel;
        _reportDialog = reportDialog;
        BindingContext = viewModel;
        Width = CardWidth;
        Anchor(Gum.Wireframe.Anchor.Center);
        Panel headerPanel = CreateHeader();
        StackPanel chipsStackPanel = CreateLinkChips();
        NoticeBox noticeBox = CreateNotice();
        Button retryButton = CreateRetryButton();
        Label loadingLabel = ViewFactory.CreateToggledLabel(
            nameof(Strings.PlayerCardLoading),
            nameof(PlayerCardViewModel.IsWaitingForProfile),
            TextStyleCatalog.Hint);
        StackPanel tilesStackPanel = CreateModeTiles();
        Panel ownNotePanel = CreateNote(CreateOwnNoteText(), nameof(PlayerCardViewModel.IsOwnNoteShown));
        Panel guestNotePanel = CreateNote(CreateGuestNoteText(), nameof(PlayerCardViewModel.IsGuestNoteShown));
        StackPanel sharedRecordStackPanel = CreateSharedRecord();
        StackPanel actionsStackPanel = CreateActions(handleHistoryClick);
        StackPanel otherActionsStackPanel = CreateOtherActions();
        Content.AddChild(headerPanel);
        Content.AddChild(chipsStackPanel);
        Content.AddChild(noticeBox);
        Content.AddChild(retryButton);
        Content.AddChild(loadingLabel);
        Content.AddChild(tilesStackPanel);
        Content.AddChild(ownNotePanel);
        Content.AddChild(guestNotePanel);
        Content.AddChild(sharedRecordStackPanel);
        Content.AddChild(actionsStackPanel);
        Content.AddChild(otherActionsStackPanel);
    }

    private Panel CreateHeader()
    {
        var avatarView = new AvatarView(AvatarSize, Palette.Accent, AvatarRingWidth);
        avatarView.SetBinding(nameof(AvatarView.IconId), nameof(PlayerCardViewModel.IconId));
        avatarView.SetBinding(nameof(AvatarView.Photo), nameof(PlayerCardViewModel.PhotoBytes));
        StackPanel nameStackPanel = CreateName();
        var identityStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = HeaderSpacing,
        };
        identityStackPanel.AddChild(avatarView);
        identityStackPanel.AddChild(nameStackPanel);
        Button closeButton = ViewFactory.CreateButton(
            nameof(Strings.PlayerCardCloseButton),
            CloseButtonSize,
            CloseButtonSize);
        ButtonSkin.CreateAndAttach(closeButton, ButtonLookCatalog.Pill);
        closeButton.Anchor(Gum.Wireframe.Anchor.TopRight);
        closeButton.Click += HandleCloseClick;
        var headerPanel = new Panel
        {
            Height = FitToChildren,
            HeightUnits = DimensionUnitType.RelativeToChildren,
        };
        ViewFactory.SetFixedWidth(headerPanel, ContentWidth);
        headerPanel.AddChild(identityStackPanel);
        headerPanel.AddChild(closeButton);
        return headerPanel;
    }

    private StackPanel CreateName()
    {
        Label nicknameLabel = CreateNickname(TextStyleCatalog.RoomTitle, nameof(PlayerCardViewModel.IsNicknameShort));
        Label longNicknameLabel = CreateNickname(
            TextStyleCatalog.LongNickname,
            nameof(PlayerCardViewModel.IsNicknameLong));
        Label presenceLabel = CreatePresence();
        StackPanel nameStackPanel = ViewFactory.CreateCenteredLines(nicknameLabel, longNicknameLabel);
        nameStackPanel.AddChild(presenceLabel);
        return nameStackPanel;
    }

    private static Label CreateNickname(TextStyle textStyle, string visibilityProperty)
    {
        Label nicknameLabel = ViewFactory.CreateBoundPlayerNameLabel(nameof(PlayerCardViewModel.Nickname), textStyle);
        ViewFactory.SetFixedWidth(nicknameLabel, NicknameWidth);
        var nicknameVisual = (LabelVisual)nicknameLabel.Visual;
        nicknameVisual.MaxNumberOfLines = NicknameLines;
        nicknameVisual.IsTruncatingWithEllipsisOnLastLine = true;
        nicknameLabel.SetBinding(nameof(IsVisible), visibilityProperty);
        return nicknameLabel;
    }

    private Label CreatePresence()
    {
        Label presenceLabel = ViewFactory.CreateBoundNotice(
            nameof(PlayerCardActionsViewModel.PresenceText),
            nameof(PlayerCardActionsViewModel.IsPresenceShown),
            TextStyleCatalog.Hint);
        presenceLabel.BindingContext = _viewModel.Actions;
        return presenceLabel;
    }

    private void HandleCloseClick(object? sender, EventArgs e)
    {
        _viewModel.Close();
    }

    private StackPanel CreateLinkChips()
    {
        var chipsStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = ChipSpacing,
        };
        ViewFactory.SetFixedWidth(chipsStackPanel, ContentWidth);
        chipsStackPanel.Visual.WrapsChildren = true;
        chipsStackPanel.SetBinding(nameof(IsVisible), nameof(PlayerCardViewModel.AreLinksShown));
        foreach (LinkChipViewModel linkChip in _viewModel.LinkChips)
        {
            Panel chipPanel = CreateLinkChip(linkChip);
            chipsStackPanel.AddChild(chipPanel);
        }

        return chipsStackPanel;
    }

    private Panel CreateLinkChip(LinkChipViewModel linkChip)
    {
        var chipPanel = new Panel
        {
            Width = ChipPaddingX,
            WidthUnits = DimensionUnitType.RelativeToChildren,
            Height = ChipHeight,
            HeightUnits = DimensionUnitType.Absolute,
            BindingContext = linkChip,
        };
        chipPanel.SetBinding(nameof(IsVisible), nameof(LinkChipViewModel.IsShown));
        RectangleRuntime background = ShapeFactory.CreateRounded(Palette.White, ChipRadius);
        background.StrokeColor = Palette.BorderStrong;
        background.StrokeWidth = ChipBorderWidth;
        ShapeFactory.InsertBehindContent(chipPanel.Visual, background);
        var contentStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = ChipIconSpacing,
        };
        var iconView = new SocialNetworkIconView(ChipIconSize);
        iconView.SetBinding(nameof(SocialNetworkIconView.Network), nameof(LinkChipViewModel.Network));
        iconView.SetBinding(nameof(IsVisible), nameof(LinkChipViewModel.CanOpen));
        ViewFactory.CenterVertically(iconView);
        Label textLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(LinkChipViewModel.Text),
            TextStyleCatalog.ChatAuthor);
        ViewFactory.CenterVertically(textLabel);
        contentStackPanel.AddChild(iconView);
        contentStackPanel.AddChild(textLabel);
        ViewFactory.CenterVertically(contentStackPanel);
        contentStackPanel.X = ChipPaddingX;
        chipPanel.AddChild(contentStackPanel);
        Button openButton = CreateLinkChipCover(linkChip);
        chipPanel.AddChild(openButton);
        return chipPanel;
    }

    private Button CreateLinkChipCover(LinkChipViewModel linkChip)
    {
        Button coverButton = ViewFactory.CreateUntranslatedButton(string.Empty, ChipHeight, ChipHeight);
        ShapeFactory.HideDefaultParts(coverButton);
        coverButton.Dock(Gum.Wireframe.Dock.Fill);
        coverButton.Click += (_, _) => _viewModel.LinkDialog.Ask(linkChip);
        return coverButton;
    }

    private static NoticeBox CreateNotice()
    {
        var noticeBox = new NoticeBox(ContentWidth);
        noticeBox.SetBinding(nameof(NoticeBox.Tone), nameof(PlayerCardViewModel.NoticeTone));
        noticeBox.SetBinding(nameof(NoticeBox.Message), nameof(PlayerCardViewModel.NoticeMessage));
        noticeBox.SetBinding(nameof(IsVisible), nameof(PlayerCardViewModel.HasNotice));
        return noticeBox;
    }

    private Button CreateRetryButton()
    {
        Button retryButton = ViewFactory.CreateButton(
            nameof(Strings.CommonRetryButton),
            RetryButtonWidth,
            DialogMetrics.ButtonHeight);
        ButtonSkin.CreateAndAttach(retryButton, ButtonLookCatalog.Secondary);
        retryButton.SetBinding(nameof(IsVisible), nameof(PlayerCardViewModel.CanRetry));
        retryButton.Click += HandleRetryClick;
        return retryButton;
    }

    private async void HandleRetryClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.Reload();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The profile card could not be reloaded because the connection is closed.", ex);
        }
    }

    private StackPanel CreateModeTiles()
    {
        var tilesStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = TileSpacing,
        };
        tilesStackPanel.SetBinding(nameof(IsVisible), nameof(PlayerCardViewModel.AreRecordsShown));
        foreach (ModeTileViewModel modeTile in _viewModel.ModeTiles)
        {
            Panel tilePanel = CreateModeTile(modeTile);
            tilesStackPanel.AddChild(tilePanel);
        }

        return tilesStackPanel;
    }

    private static Panel CreateModeTile(ModeTileViewModel modeTile)
    {
        Label titleLabel = ViewFactory.CreateLabel(modeTile.TitleKey, TextStyleCatalog.FieldLabel, TileTextWidth);
        Label eloLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(ModeTileViewModel.EloText),
            TextStyleCatalog.LeaderboardTitle);
        Label summaryLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(ModeTileViewModel.SummaryText),
            TextStyleCatalog.IdentityDetail,
            TileTextWidth);
        var textStackPanel = new StackPanel
        {
            X = TilePaddingX,
            Y = TilePaddingY,
            Spacing = TileTextSpacing,
        };
        textStackPanel.AddChild(titleLabel);
        textStackPanel.AddChild(eloLabel);
        textStackPanel.AddChild(summaryLabel);
        var tilePanel = new Panel
        {
            Width = TileWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Height = TilePaddingY,
            HeightUnits = DimensionUnitType.RelativeToChildren,
            BindingContext = modeTile,
        };
        tilePanel.SetBinding(nameof(IsVisible), nameof(ModeTileViewModel.IsShown));
        RectangleRuntime background = ShapeFactory.CreateRounded(Palette.White, TileRadius);
        background.StrokeColor = Palette.Border;
        background.StrokeWidth = SurfaceBorderWidth;
        ShapeFactory.InsertBehindContent(tilePanel.Visual, background);
        tilePanel.AddChild(textStackPanel);
        return tilePanel;
    }

    private static StackPanel CreateOwnNoteText()
    {
        Label titleLabel = ViewFactory.CreateLabel(
            nameof(Strings.PlayerCardOwnViewTitle),
            TextStyleCatalog.SectionLabel,
            NoteTextWidth);
        Label detailLabel = ViewFactory.CreateLabel(
            nameof(Strings.PlayerCardOwnViewDetail),
            TextStyleCatalog.DialogMessage,
            NoteTextWidth);
        var noteStackPanel = new StackPanel
        {
            Spacing = NoteTextSpacing,
        };
        noteStackPanel.AddChild(titleLabel);
        noteStackPanel.AddChild(detailLabel);
        return noteStackPanel;
    }

    private static StackPanel CreateGuestNoteText()
    {
        Label detailLabel = ViewFactory.CreateLabel(
            nameof(Strings.PlayerCardGuestDetail),
            TextStyleCatalog.DialogMessage,
            NoteTextWidth);
        var noteStackPanel = new StackPanel();
        noteStackPanel.AddChild(detailLabel);
        return noteStackPanel;
    }

    private static Panel CreateNote(StackPanel noteStackPanel, string visibilityProperty)
    {
        noteStackPanel.X = NotePaddingX;
        noteStackPanel.Y = NotePaddingY;
        var notePanel = new Panel
        {
            Width = ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Height = NotePaddingY,
            HeightUnits = DimensionUnitType.RelativeToChildren,
        };
        notePanel.SetBinding(nameof(IsVisible), visibilityProperty);
        RectangleRuntime background = ShapeFactory.CreateRounded(Palette.White, NoteRadius);
        background.StrokeColor = Palette.Border;
        background.StrokeWidth = SurfaceBorderWidth;
        ShapeFactory.InsertBehindContent(notePanel.Visual, background);
        notePanel.AddChild(noteStackPanel);
        return notePanel;
    }

    private StackPanel CreateActions(EventHandler handleHistoryClick)
    {
        Button editButton = CreateEditButton();
        Button historyButton = ViewFactory.CreateButton(
            nameof(Strings.PlayerCardHistoryButton),
            HistoryButtonWidth,
            DialogMetrics.ButtonHeight);
        ButtonSkin.CreateAndAttach(historyButton, ButtonLookCatalog.Secondary);
        historyButton.SetBinding(nameof(IsVisible), nameof(PlayerCardViewModel.IsHistoryShown));
        historyButton.Click += handleHistoryClick;
        var actionsStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = ActionSpacing,
        };
        actionsStackPanel.AddChild(editButton);
        actionsStackPanel.AddChild(historyButton);
        return actionsStackPanel;
    }

    private StackPanel CreateSharedRecord()
    {
        Label scoreTitleLabel = ViewFactory.CreateLabel(
            nameof(Strings.PlayerCardScoreTitle),
            TextStyleCatalog.SectionLabel,
            ContentWidth);
        Label scoreLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(PlayerCardViewModel.ScoreText),
            TextStyleCatalog.DialogMessage,
            ContentWidth);
        Label matchesTitleLabel = ViewFactory.CreateLabel(
            nameof(Strings.PlayerCardSharedMatchesTitle),
            TextStyleCatalog.SectionLabel,
            ContentWidth);
        Label noMatchesLabel = ViewFactory.CreateToggledLabel(
            nameof(Strings.PlayerCardNoSharedMatches),
            nameof(PlayerCardViewModel.IsNoSharedMatchesShown),
            TextStyleCatalog.Hint);
        var sharedStackPanel = new StackPanel
        {
            Spacing = SharedSectionSpacing,
        };
        sharedStackPanel.SetBinding(nameof(IsVisible), nameof(PlayerCardViewModel.IsSharedRecordShown));
        sharedStackPanel.AddChild(scoreTitleLabel);
        sharedStackPanel.AddChild(scoreLabel);
        sharedStackPanel.AddChild(matchesTitleLabel);
        sharedStackPanel.AddChild(noMatchesLabel);
        StackPanel matchesStackPanel = CreateSharedMatches();
        sharedStackPanel.AddChild(matchesStackPanel);
        return sharedStackPanel;
    }

    private StackPanel CreateSharedMatches()
    {
        var matchesStackPanel = new StackPanel
        {
            Spacing = SharedMatchSpacing,
        };
        foreach (SharedMatchRowViewModel sharedMatchRow in _viewModel.SharedMatchRows)
        {
            StackPanel rowStackPanel = CreateSharedMatchRow(sharedMatchRow);
            matchesStackPanel.AddChild(rowStackPanel);
        }

        return matchesStackPanel;
    }

    private static StackPanel CreateSharedMatchRow(SharedMatchRowViewModel sharedMatchRow)
    {
        Label resultLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(SharedMatchRowViewModel.ResultText),
            TextStyleCatalog.ChatAuthor,
            SharedResultWidth);
        Label detailLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(SharedMatchRowViewModel.DetailText),
            TextStyleCatalog.Hint);
        var rowStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = SharedRowSpacing,
            BindingContext = sharedMatchRow,
        };
        rowStackPanel.SetBinding(nameof(IsVisible), nameof(SharedMatchRowViewModel.IsShown));
        rowStackPanel.AddChild(resultLabel);
        rowStackPanel.AddChild(detailLabel);
        return rowStackPanel;
    }

    private StackPanel CreateOtherActions()
    {
        PlayerCardActionsViewModel actions = _viewModel.Actions;
        Button addFriendButton = CreateOtherActionButton(
            nameof(Strings.PlayerCardAddFriend),
            nameof(PlayerCardActionsViewModel.IsAddFriendShown),
            ButtonLookCatalog.Primary);
        addFriendButton.SetBinding(nameof(IsEnabled), nameof(PlayerCardActionsViewModel.CanAddFriend));
        addFriendButton.Click += HandleAddFriendClick;
        Button requestSentButton = CreateOtherActionButton(
            nameof(Strings.FriendsRequestSent),
            nameof(PlayerCardActionsViewModel.IsRequestSent),
            ButtonLookCatalog.Secondary);
        requestSentButton.IsEnabled = false;
        Button acceptButton = CreateOtherActionButton(
            nameof(Strings.FriendsAccept),
            nameof(PlayerCardActionsViewModel.IsAcceptShown),
            ButtonLookCatalog.Primary);
        acceptButton.SetBinding(nameof(IsEnabled), nameof(PlayerCardActionsViewModel.CanAcceptRequest));
        acceptButton.Click += HandleAcceptClick;
        Button challengeButton = CreateOtherActionButton(
            nameof(Strings.FriendsChallenge),
            nameof(PlayerCardActionsViewModel.IsFriend),
            ButtonLookCatalog.Primary);
        challengeButton.SetBinding(nameof(IsEnabled), nameof(PlayerCardActionsViewModel.CanChallenge));
        challengeButton.Click += HandleChallengeClick;
        Button removeButton = CreateOtherActionButton(
            nameof(Strings.FriendsRemoveFriend),
            nameof(PlayerCardActionsViewModel.IsFriend),
            ButtonLookCatalog.Secondary);
        removeButton.Click += HandleRemoveClick;
        Button reportButton = CreateOtherActionButton(
            nameof(Strings.ReportPlayer),
            nameof(PlayerCardActionsViewModel.AreShown),
            ButtonLookCatalog.Secondary);
        reportButton.Click += HandleReportClick;
        var buttonsStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = ActionSpacing,
        };
        buttonsStackPanel.AddChild(addFriendButton);
        buttonsStackPanel.AddChild(requestSentButton);
        buttonsStackPanel.AddChild(acceptButton);
        buttonsStackPanel.AddChild(challengeButton);
        buttonsStackPanel.AddChild(removeButton);
        buttonsStackPanel.AddChild(reportButton);
        Label errorLabel = ViewFactory.CreateBoundNotice(
            nameof(PlayerCardActionsViewModel.ErrorText),
            nameof(PlayerCardActionsViewModel.HasError),
            TextStyleCatalog.FieldError);
        var otherActionsStackPanel = new StackPanel
        {
            Spacing = SharedSectionSpacing,
            BindingContext = actions,
        };
        otherActionsStackPanel.AddChild(buttonsStackPanel);
        otherActionsStackPanel.AddChild(errorLabel);
        otherActionsStackPanel.SetBinding(nameof(IsVisible), nameof(PlayerCardActionsViewModel.AreShown));
        return otherActionsStackPanel;
    }

    private static Button CreateOtherActionButton(string textKey, string visibilityProperty, ButtonLook buttonLook)
    {
        Button actionButton = ViewFactory.CreateButton(textKey, OtherActionButtonWidth, DialogMetrics.ButtonHeight);
        ButtonSkin.CreateAndAttach(actionButton, buttonLook);
        actionButton.SetBinding(nameof(IsVisible), visibilityProperty);
        return actionButton;
    }

    private async void HandleAddFriendClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.Actions.AddFriend();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The friend request could not be sent because the connection is closed.", ex);
        }
    }

    private async void HandleAcceptClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.Actions.AcceptRequest();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The friend request could not be accepted because the connection is closed.", ex);
        }
    }

    private void HandleChallengeClick(object? sender, EventArgs e)
    {
        _viewModel.Actions.RequestChallenge();
    }

    private void HandleRemoveClick(object? sender, EventArgs e)
    {
        _viewModel.Actions.RequestRemoval();
    }

    private void HandleReportClick(object? sender, EventArgs e)
    {
        string nickname = _viewModel.Actions.Nickname;
        _viewModel.Close();
        _reportDialog.OpenFromProfile(nickname);
    }

    private Button CreateEditButton()
    {
        Button editButton = ViewFactory.CreateButton(
            nameof(Strings.SettingsEditProfileButton),
            EditButtonWidth,
            DialogMetrics.ButtonHeight);
        ButtonSkin.CreateAndAttach(editButton, ButtonLookCatalog.Primary);
        editButton.SetBinding(nameof(IsVisible), nameof(PlayerCardViewModel.CanEditProfile));
        editButton.Click += HandleEditClick;
        return editButton;
    }

    private async void HandleEditClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.EditProfile();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The profile editor could not be opened because the connection is closed.", ex);
        }
    }
}
