using System;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Screens.MainMenu.Profile;
using Bastion.Client.Screens.MainMenu.Security;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Settings;

public sealed class SettingsPanel : Panel
{
    private const float PanelWidth = 920;
    private const float PanelHeight = 600;
    private const float PanelY = 104;
    private const float SectionColumnWidth = 220;
    private const float SectionColumnPaddingX = 22;
    private const float SectionColumnPaddingTop = 30;
    private const float SectionColumnSpacing = 18;
    private const float SectionItemWidth = SectionColumnWidth - (SectionColumnPaddingX * HorizontalSideCount);
    private const float SectionItemHeight = 44;
    private const float SectionItemRadius = 12;
    private const float SectionItemPaddingX = 16;
    private const float ContentX = SectionColumnWidth + ContentPaddingX;
    private const float ContentPaddingX = 30;
    private const float ContentPaddingTop = 30;
    private const float ContentWidth = PanelWidth - SectionColumnWidth - (ContentPaddingX * HorizontalSideCount);
    private const float ContentSpacing = 16;
    private const float HeaderHeight = 36;
    private const float CloseButtonSize = 36;
    private const float IdentityHeight = 78;
    private const float IdentityRadius = 18;
    private const float IdentityPaddingX = 18;
    private const float IdentitySpacing = 14;
    private const float AvatarSize = 46;
    private const float AvatarRingWidth = 2.5f;
    private const float SurfaceBorderWidth = 1.5f;
    private const float RowHeight = 58;
    private const float RowButtonWidth = 130;
    private const float RowButtonHeight = 40;
    private const float RowTextWidth = ContentWidth - RowButtonWidth - ContentSpacing;
    private const float LogoutButtonHeight = 48;
    private const float LanguagePickerWidth = 200;
    private const float LanguageRowTextWidth = ContentWidth - LanguagePickerWidth - ContentSpacing;
    private const int HorizontalSideCount = 2;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(SettingsPanel));

    private readonly SettingsViewModel _viewModel;
    private readonly OwnAvatarViewModel _ownAvatar;

    public SettingsPanel(SettingsViewModel viewModel, OwnAvatarViewModel ownAvatar)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(ownAvatar);

        _viewModel = viewModel;
        _ownAvatar = ownAvatar;
        BindingContext = viewModel;
        Width = PanelWidth;
        WidthUnits = DimensionUnitType.Absolute;
        Height = PanelHeight;
        HeightUnits = DimensionUnitType.Absolute;
        Anchor(Gum.Wireframe.Anchor.Top);
        Y = PanelY;
        SetBinding(nameof(IsVisible), nameof(SettingsViewModel.IsOpen));
        StackPanel sectionColumnStackPanel = CreateSectionColumn();
        StackPanel accountStackPanel = CreateAccountSection();
        StackPanel languageStackPanel = CreateLanguageSection();
        AddChild(sectionColumnStackPanel);
        AddChild(accountStackPanel);
        AddChild(languageStackPanel);
        CardSkin.Apply(Visual);
    }

    private StackPanel CreateSectionColumn()
    {
        Label titleLabel = ViewFactory.CreateLabel(nameof(Strings.SettingsTitle), TextStyleCatalog.DialogTitle);
        Panel accountItemPanel = CreateSectionItem(
            nameof(Strings.SettingsAccountSection),
            nameof(SettingsViewModel.IsAccountSectionSelected),
            HandleAccountSectionClick);
        Panel languageItemPanel = CreateSectionItem(
            nameof(Strings.SettingsLanguageSection),
            nameof(SettingsViewModel.IsLanguageSectionSelected),
            HandleLanguageSectionClick);
        var columnStackPanel = new StackPanel
        {
            X = SectionColumnPaddingX,
            Y = SectionColumnPaddingTop,
            Spacing = SectionColumnSpacing,
        };
        columnStackPanel.AddChild(titleLabel);
        columnStackPanel.AddChild(accountItemPanel);
        columnStackPanel.AddChild(languageItemPanel);
        return columnStackPanel;
    }

    private static Panel CreateSectionItem(string textKey, string selectedProperty, EventHandler handleClick)
    {
        Label itemLabel = ViewFactory.CreateLabel(textKey, TextStyleCatalog.SettingsSectionItem);
        ViewFactory.CenterVertically(itemLabel);
        itemLabel.X = SectionItemPaddingX;
        Panel selectionPanel = CreateSectionSelection(selectedProperty);
        Button itemButton = ViewFactory.CreateButton(string.Empty, SectionItemWidth, SectionItemHeight);
        ButtonSkin.CreateAndAttach(itemButton, ButtonLookCatalog.Plain);
        itemButton.SetBinding(nameof(IsEnabled), nameof(SettingsViewModel.IsIdle));
        itemButton.Click += handleClick;
        var itemPanel = new Panel
        {
            Width = SectionItemWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Height = SectionItemHeight,
            HeightUnits = DimensionUnitType.Absolute,
        };
        itemPanel.AddChild(selectionPanel);
        itemPanel.AddChild(itemButton);
        itemPanel.AddChild(itemLabel);
        return itemPanel;
    }

    private static Panel CreateSectionSelection(string selectedProperty)
    {
        var selectionPanel = new Panel
        {
            Width = SectionItemWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Height = SectionItemHeight,
            HeightUnits = DimensionUnitType.Absolute,
        };
        RectangleRuntime surface = ShapeFactory.CreateRounded(Palette.White, SectionItemRadius);
        surface.StrokeColor = Palette.Border;
        surface.StrokeWidth = SurfaceBorderWidth;
        selectionPanel.AddChild(surface);
        selectionPanel.SetBinding(nameof(IsVisible), selectedProperty);
        return selectionPanel;
    }

    private void HandleAccountSectionClick(object? sender, EventArgs e)
    {
        _viewModel.SelectSection(SettingsSection.Account);
    }

    private void HandleLanguageSectionClick(object? sender, EventArgs e)
    {
        _viewModel.SelectSection(SettingsSection.Language);
    }

    private StackPanel CreateAccountSection()
    {
        Panel headerPanel = CreateHeader(nameof(Strings.SettingsAccountSection));
        Label hintLabel = ViewFactory.CreateLabel(
            nameof(Strings.SettingsAccountHint),
            TextStyleCatalog.Hint,
            ContentWidth);
        Panel identityPanel = CreateIdentity();
        Panel passwordRowPanel = CreatePasswordRow();
        Panel twoFactorRowPanel = CreateTwoFactorRow();
        NoticeBox settingsNoticeBox = CreateSettingsNotice();
        NoticeBox twoFactorNoticeBox = CreateTwoFactorNotice();
        StackPanel logoutStackPanel = CreateLogout();
        StackPanel contentStackPanel = CreateContent(nameof(SettingsViewModel.IsAccountSectionSelected));
        contentStackPanel.AddChild(headerPanel);
        contentStackPanel.AddChild(hintLabel);
        contentStackPanel.AddChild(identityPanel);
        contentStackPanel.AddChild(passwordRowPanel);
        contentStackPanel.AddChild(twoFactorRowPanel);
        contentStackPanel.AddChild(settingsNoticeBox);
        contentStackPanel.AddChild(twoFactorNoticeBox);
        contentStackPanel.AddChild(logoutStackPanel);
        return contentStackPanel;
    }

    private StackPanel CreateLanguageSection()
    {
        Panel headerPanel = CreateHeader(nameof(Strings.SettingsLanguageSection));
        Label hintLabel = ViewFactory.CreateLabel(
            nameof(Strings.SettingsLanguageHint),
            TextStyleCatalog.Hint,
            ContentWidth);
        Panel languageRowPanel = CreateLanguageRow();
        NoticeBox saveFailureNoticeBox = CreateLanguageSaveFailureNotice();
        StackPanel contentStackPanel = CreateContent(nameof(SettingsViewModel.IsLanguageSectionSelected));
        contentStackPanel.AddChild(headerPanel);
        contentStackPanel.AddChild(hintLabel);
        contentStackPanel.AddChild(languageRowPanel);
        contentStackPanel.AddChild(saveFailureNoticeBox);
        contentStackPanel.AddChild(CreateLanguageRetryButton());
        return contentStackPanel;
    }

    private static StackPanel CreateContent(string visibleProperty)
    {
        var contentStackPanel = new StackPanel
        {
            X = ContentX,
            Y = ContentPaddingTop,
            Width = ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Spacing = ContentSpacing,
        };
        contentStackPanel.SetBinding(nameof(IsVisible), visibleProperty);
        return contentStackPanel;
    }

    private Panel CreateLanguageRow()
    {
        Label titleLabel = ViewFactory.CreateLabel(
            nameof(Strings.SettingsLanguageTitle),
            TextStyleCatalog.SettingsRowTitle);
        Label detailLabel = ViewFactory.CreateLabel(
            nameof(Strings.SettingsLanguageDetail),
            TextStyleCatalog.SettingsRowDetail,
            LanguageRowTextWidth);
        var languagePicker = new LanguagePicker(LanguagePickerWidth, RowButtonHeight)
        {
            BindingContext = _viewModel.Language,
        };
        languagePicker.SetBinding(nameof(LanguagePicker.Items), nameof(LanguageSettingsViewModel.Languages));
        languagePicker.SetBinding(
            nameof(LanguagePicker.SelectedObject),
            nameof(LanguageSettingsViewModel.SelectedLanguage));
        return CreateSettingRow(titleLabel, detailLabel, languagePicker);
    }

    private NoticeBox CreateLanguageSaveFailureNotice()
    {
        var noticeBox = new NoticeBox(ContentWidth)
        {
            BindingContext = _viewModel.Language,
            Tone = NoticeTone.Warning,
        };
        noticeBox.SetBinding(nameof(NoticeBox.Message), nameof(LanguageSettingsViewModel.SaveFailureMessage));
        noticeBox.SetBinding(nameof(IsVisible), nameof(LanguageSettingsViewModel.HasSaveFailed));
        return noticeBox;
    }

    private Button CreateLanguageRetryButton()
    {
        Button retryButton = ViewFactory.CreateButton(
            nameof(Strings.CommonRetryButton),
            RowButtonWidth,
            RowButtonHeight);
        ButtonSkin.CreateAndAttach(retryButton, ButtonLookCatalog.Pill);
        retryButton.BindingContext = _viewModel.Language;
        retryButton.SetBinding(nameof(IsVisible), nameof(LanguageSettingsViewModel.HasSaveFailed));
        retryButton.SetBinding(nameof(IsEnabled), nameof(LanguageSettingsViewModel.CanRetry));
        retryButton.Click += HandleLanguageRetryClick;
        return retryButton;
    }

    private async void HandleLanguageRetryClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.Language.SaveInAccount();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The language could not be saved because the connection is closed.", ex);
        }
    }

    private Panel CreateHeader(string titleKey)
    {
        Label titleLabel = ViewFactory.CreateLabel(titleKey, TextStyleCatalog.DialogTitle);
        ViewFactory.CenterVertically(titleLabel);
        Button closeButton = ViewFactory.CreateButton(
            nameof(Strings.SettingsCloseButton),
            CloseButtonSize,
            CloseButtonSize);
        ButtonSkin.CreateAndAttach(closeButton, ButtonLookCatalog.Pill);
        closeButton.Anchor(Gum.Wireframe.Anchor.Right);
        closeButton.SetBinding(nameof(IsEnabled), nameof(SettingsViewModel.IsIdle));
        closeButton.Click += HandleCloseClick;

        Panel headerPanel = CreateRow(HeaderHeight);
        headerPanel.AddChild(titleLabel);
        headerPanel.AddChild(closeButton);
        return headerPanel;
    }

    private void HandleCloseClick(object? sender, EventArgs e)
    {
        _viewModel.Close();
    }

    private static Panel CreateRow(float height)
    {
        return new Panel
        {
            Width = ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Height = height,
            HeightUnits = DimensionUnitType.Absolute,
        };
    }

    private Panel CreateIdentity()
    {
        var avatarView = new AvatarView(AvatarSize, Palette.IdentityAccent, AvatarRingWidth)
        {
            BindingContext = _ownAvatar,
        };
        avatarView.SetBinding(nameof(AvatarView.IconId), nameof(OwnAvatarViewModel.IconId));
        avatarView.SetBinding(nameof(AvatarView.Photo), nameof(OwnAvatarViewModel.PhotoBytes));
        Label nicknameLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(SettingsViewModel.Nickname),
            TextStyleCatalog.IdentityName);
        ViewFactory.CenterVertically(nicknameLabel);
        var identityStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = IdentitySpacing,
            X = IdentityPaddingX,
        };
        identityStackPanel.AddChild(avatarView);
        identityStackPanel.AddChild(nicknameLabel);
        ViewFactory.CenterVertically(identityStackPanel);

        Button editProfileButton = CreateRowButton(nameof(Strings.SettingsEditProfileButton));
        editProfileButton.Anchor(Gum.Wireframe.Anchor.Right);
        editProfileButton.X = -IdentityPaddingX;
        editProfileButton.Click += HandleEditProfileClick;

        Panel identityPanel = CreateRow(IdentityHeight);
        identityPanel.AddChild(identityStackPanel);
        identityPanel.AddChild(editProfileButton);
        RectangleRuntime surface = ShapeFactory.CreateRounded(Palette.White, IdentityRadius);
        surface.StrokeColor = Palette.BorderStrong;
        surface.StrokeWidth = SurfaceBorderWidth;
        ShapeFactory.InsertBehindContent(identityPanel.Visual, surface);
        return identityPanel;
    }

    private async void HandleEditProfileClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.OpenProfileEdit();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The profile could not be loaded because the connection is closed.", ex);
        }
    }

    private Panel CreatePasswordRow()
    {
        Label titleLabel = ViewFactory.CreateLabel(
            nameof(Strings.SettingsPasswordTitle),
            TextStyleCatalog.SettingsRowTitle);
        Label detailLabel = ViewFactory.CreateLabel(
            nameof(Strings.SettingsPasswordDetail),
            TextStyleCatalog.SettingsRowDetail,
            RowTextWidth);
        Button changeButton = CreateRowButton(nameof(Strings.SettingsPasswordChangeButton));
        changeButton.Click += HandlePasswordChangeClick;
        return CreateSettingRow(titleLabel, detailLabel, changeButton);
    }

    private static Button CreateRowButton(string textKey)
    {
        Button button = ViewFactory.CreateButton(textKey, RowButtonWidth, RowButtonHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Secondary);
        button.SetBinding(nameof(IsEnabled), nameof(SettingsViewModel.IsIdle));
        return button;
    }

    private static Panel CreateSettingRow(Label titleLabel, Label detailLabel, FrameworkElement actionElement)
    {
        var textStackPanel = new StackPanel
        {
            Spacing = PanelMetrics.TextSpacing,
        };
        textStackPanel.AddChild(titleLabel);
        textStackPanel.AddChild(detailLabel);
        ViewFactory.CenterVertically(textStackPanel);
        actionElement.Anchor(Gum.Wireframe.Anchor.Right);

        Panel rowPanel = CreateRow(RowHeight);
        rowPanel.AddChild(textStackPanel);
        rowPanel.AddChild(actionElement);
        return rowPanel;
    }

    private void HandlePasswordChangeClick(object? sender, EventArgs e)
    {
        _viewModel.OpenPasswordChange();
    }

    private Panel CreateTwoFactorRow()
    {
        TwoFactorSettingsViewModel twoFactor = _viewModel.TwoFactor;
        Label titleLabel = ViewFactory.CreateLabel(nameof(Strings.TwoFactorTitle), TextStyleCatalog.SettingsRowTitle);
        Label statusLabel = ViewFactory.CreateBoundLabel(
            nameof(TwoFactorSettingsViewModel.StatusTextKey),
            TextStyleCatalog.SettingsRowDetail,
            RowTextWidth);
        statusLabel.BindingContext = twoFactor;
        Button changeButton = ViewFactory.CreateBoundButton(
            nameof(TwoFactorSettingsViewModel.ChangeButtonTextKey),
            RowButtonWidth,
            RowButtonHeight);
        ButtonSkin.CreateAndAttach(changeButton, ButtonLookCatalog.Secondary);
        changeButton.BindingContext = twoFactor;
        changeButton.SetBinding(nameof(IsEnabled), nameof(TwoFactorSettingsViewModel.IsIdle));
        changeButton.SetBinding(nameof(IsVisible), nameof(TwoFactorSettingsViewModel.ShowsChangeButton));
        changeButton.Click += HandleTwoFactorChangeClick;
        return CreateSettingRow(titleLabel, statusLabel, changeButton);
    }

    private async void HandleTwoFactorChangeClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.BeginTwoFactorChange();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The second factor could not be read because the connection is closed.", ex);
        }
    }

    private static NoticeBox CreateSettingsNotice()
    {
        var noticeBox = new NoticeBox(ContentWidth);
        noticeBox.SetBinding(nameof(NoticeBox.Tone), nameof(SettingsViewModel.NoticeTone));
        noticeBox.SetBinding(nameof(NoticeBox.Message), nameof(SettingsViewModel.NoticeMessage));
        noticeBox.SetBinding(nameof(IsVisible), nameof(SettingsViewModel.HasNotice));
        return noticeBox;
    }

    private NoticeBox CreateTwoFactorNotice()
    {
        var noticeBox = new NoticeBox(ContentWidth)
        {
            BindingContext = _viewModel.TwoFactor,
        };
        noticeBox.SetBinding(nameof(NoticeBox.Tone), nameof(TwoFactorSettingsViewModel.NoticeTone));
        noticeBox.SetBinding(nameof(NoticeBox.Message), nameof(TwoFactorSettingsViewModel.NoticeMessage));
        noticeBox.SetBinding(nameof(IsVisible), nameof(TwoFactorSettingsViewModel.HasOverviewNotice));
        return noticeBox;
    }

    private StackPanel CreateLogout()
    {
        Button logoutButton = ViewFactory.CreateButton(
            nameof(Strings.SettingsLogoutButton),
            ContentWidth,
            LogoutButtonHeight);
        ButtonSkin.CreateAndAttach(logoutButton, ButtonLookCatalog.Secondary);
        logoutButton.SetBinding(nameof(IsEnabled), nameof(SettingsViewModel.IsIdle));
        logoutButton.Click += HandleLogoutClick;
        Label detailLabel = ViewFactory.CreateLabel(
            nameof(Strings.SettingsLogoutDetail),
            TextStyleCatalog.SettingsRowDetail,
            ContentWidth);
        var logoutStackPanel = new StackPanel
        {
            Spacing = PanelMetrics.TextSpacing,
        };
        logoutStackPanel.AddChild(logoutButton);
        logoutStackPanel.AddChild(detailLabel);
        return logoutStackPanel;
    }

    private void HandleLogoutClick(object? sender, EventArgs e)
    {
        _viewModel.AskToLogOut();
    }
}
