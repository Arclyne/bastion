using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Bastion.Domain.Profiles;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Settings;

public sealed class ProfileEditDialogView : DialogCard
{
    private const float CardWidth = 880;
    private const float ContentWidth = CardWidth - (DialogMetrics.PaddingX * HorizontalSideCount);
    private const float IconColumnWidth = 428;
    private const float ColumnSpacing = 36;
    private const float LinkColumnWidth = ContentWidth - IconColumnWidth - ColumnSpacing;
    private const float PreviewSize = 64;
    private const float PreviewRingWidth = 3;
    private const float PreviewSpacing = 14;
    private const float PreviewHintWidth = IconColumnWidth - PreviewSize - PreviewSpacing;
    private const float IconTileSize = 44;
    private const float IconTileSpacing = 6;
    private const float IconImageInset = 6;
    private const float IconImageSize = IconTileSize - IconImageInset;
    private const float NoRing = 0;
    private const float DropZoneHeight = 52;
    private const float DropZonePaddingX = 14;
    private const float DropZoneRadius = 14;
    private const float DropZoneBorderWidth = 2;
    private const float DropZoneTextWidth = IconColumnWidth - (DropZonePaddingX * HorizontalSideCount);
    private const float RemovePhotoButtonWidth = 132;
    private const float RemovePhotoButtonHeight = 36;
    private const int IconsPerRow = 8;
    private const float RemoveButtonWidth = 84;
    private const float LinkFieldSpacing = 8;
    private const float LinkFieldWidth = LinkColumnWidth - RemoveButtonWidth - LinkFieldSpacing;
    private const float LinkRowHeight = 44;
    private const float ColumnSpacingY = 8;

    private const float FooterNoteWidth = ContentWidth - (DialogMetrics.ButtonWidth * ButtonsInFooter)
        - (DialogMetrics.ButtonSpacing * ButtonsInFooter);

    private const float FitToChildren = 0;
    private const int ButtonsInFooter = 2;
    private const int HorizontalSideCount = 2;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(ProfileEditDialogView));

    private readonly ProfileEditViewModel _viewModel;
    private readonly AvatarView _previewAvatar;
    private readonly List<TextField> _linkTextFields;
    private readonly InputChain _inputChain;

    public ProfileEditDialogView(ProfileEditViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        _viewModel = viewModel;
        _previewAvatar = new AvatarView(PreviewSize, Palette.IdentityAccent, PreviewRingWidth);
        _previewAvatar.SetBinding(nameof(AvatarView.IconId), nameof(ProfileEditViewModel.SelectedIconId));
        _previewAvatar.SetBinding<ProfileEditViewModel>(
            nameof(AvatarView.Photo),
            profileEdit => profileEdit.Photo.PhotoBytes);
        BindingContext = viewModel;
        _linkTextFields = [.. viewModel.LinkSlots.Select(CreateLinkField)];
        _inputChain = new InputChain([.. _linkTextFields]);
        _inputChain.Committed += HandleSaveRequested;
        Width = CardWidth;
        Anchor(Gum.Wireframe.Anchor.Center);
        Label titleLabel = ViewFactory.CreateLabel(nameof(Strings.ProfileEditTitle), TextStyleCatalog.DialogTitle);
        NoticeBox noticeBox = CreateNotice();
        StackPanel columnsStackPanel = CreateColumns();
        StackPanel footerStackPanel = CreateFooter();
        Content.AddChild(titleLabel);
        Content.AddChild(noticeBox);
        Content.AddChild(columnsStackPanel);
        Content.AddChild(footerStackPanel);
        _viewModel.PropertyChanged += HandleViewModelPropertyChanged;
    }

    private static TextField CreateLinkField(LinkSlotViewModel slot)
    {
        var linkTextField = new TextField
        {
            Placeholder = nameof(Strings.ProfileEditLinkPlaceholder),
            Width = LinkFieldWidth,
            Height = LinkRowHeight,
            BindingContext = slot,
        };
        linkTextField.SetBinding(nameof(TextField.Text), nameof(LinkSlotViewModel.Text));
        linkTextField.SetBinding(nameof(TextField.HasError), nameof(LinkSlotViewModel.HasError));
        linkTextField.SetBinding(nameof(IsEnabled), nameof(LinkSlotViewModel.IsEditable));
        SingleLineInput.Attach(linkTextField);
        return linkTextField;
    }

    private static NoticeBox CreateNotice()
    {
        var noticeBox = new NoticeBox(ContentWidth);
        noticeBox.SetBinding(nameof(NoticeBox.Tone), nameof(ProfileEditViewModel.NoticeTone));
        noticeBox.SetBinding(nameof(NoticeBox.Message), nameof(ProfileEditViewModel.NoticeMessage));
        noticeBox.SetBinding(nameof(IsVisible), nameof(ProfileEditViewModel.HasNotice));
        return noticeBox;
    }

    private StackPanel CreateColumns()
    {
        StackPanel iconStackPanel = CreateIconColumn();
        StackPanel linkStackPanel = CreateLinkColumn();
        var columnsStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = ColumnSpacing,
        };
        columnsStackPanel.SetBinding(nameof(IsVisible), nameof(ProfileEditViewModel.IsFormShown));
        columnsStackPanel.AddChild(iconStackPanel);
        columnsStackPanel.AddChild(linkStackPanel);
        return columnsStackPanel;
    }

    private StackPanel CreateIconColumn()
    {
        Label captionLabel = ViewFactory.CreateLabel(nameof(Strings.ProfileEditIconLabel), TextStyleCatalog.FieldLabel);
        StackPanel previewStackPanel = CreatePreview();
        StackPanel gridStackPanel = CreateIconGrid();
        var columnStackPanel = new StackPanel
        {
            Spacing = ColumnSpacingY,
        };
        ViewFactory.SetFixedWidth(columnStackPanel, IconColumnWidth);
        columnStackPanel.AddChild(captionLabel);
        columnStackPanel.AddChild(previewStackPanel);
        columnStackPanel.AddChild(gridStackPanel);
        columnStackPanel.AddChild(CreateDropZone());
        columnStackPanel.AddChild(CreatePhotoError());
        return columnStackPanel;
    }

    private StackPanel CreatePreview()
    {
        Label hintLabel = ViewFactory.CreateLabel(
            nameof(Strings.ProfileEditIconHint),
            TextStyleCatalog.Hint,
            PreviewHintWidth);
        Button removePhotoButton = ViewFactory.CreateButton(
            nameof(Strings.ProfileEditRemovePhoto),
            RemovePhotoButtonWidth,
            RemovePhotoButtonHeight);
        ButtonSkin.CreateAndAttach(removePhotoButton, ButtonLookCatalog.Secondary);
        removePhotoButton.BindingContext = _viewModel.Photo;
        removePhotoButton.SetBinding(nameof(IsVisible), nameof(ProfilePhotoViewModel.CanRemove));
        removePhotoButton.Click += HandleRemovePhotoClick;
        var textStackPanel = new StackPanel
        {
            Spacing = ColumnSpacingY,
        };
        textStackPanel.AddChild(hintLabel);
        textStackPanel.AddChild(removePhotoButton);
        ViewFactory.CenterVertically(textStackPanel);
        var previewStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = PreviewSpacing,
        };
        previewStackPanel.AddChild(_previewAvatar);
        previewStackPanel.AddChild(textStackPanel);
        return previewStackPanel;
    }

    private static Panel CreateDropZone()
    {
        var dropZonePanel = new Panel
        {
            Height = DropZoneHeight,
            HeightUnits = DimensionUnitType.Absolute,
        };
        ViewFactory.SetFixedWidth(dropZonePanel, IconColumnWidth);
        RectangleRuntime background = ShapeFactory.CreateRounded(Palette.Background, DropZoneRadius);
        background.StrokeColor = Palette.BorderStrong;
        background.StrokeWidth = DropZoneBorderWidth;
        ShapeFactory.InsertBehindContent(dropZonePanel.Visual, background);
        Label hintLabel = ViewFactory.CreateLabel(
            nameof(Strings.ProfileEditPhotoDropHint),
            TextStyleCatalog.Hint,
            DropZoneTextWidth);
        hintLabel.X = DropZonePaddingX;
        ViewFactory.CenterVertically(hintLabel);
        dropZonePanel.AddChild(hintLabel);
        return dropZonePanel;
    }

    private Label CreatePhotoError()
    {
        Label errorLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(ProfilePhotoViewModel.ErrorText),
            TextStyleCatalog.FieldError,
            IconColumnWidth);
        errorLabel.BindingContext = _viewModel.Photo;
        errorLabel.SetBinding(nameof(IsVisible), nameof(ProfilePhotoViewModel.HasError));
        return errorLabel;
    }

    private void HandleRemovePhotoClick(object? sender, EventArgs e)
    {
        _viewModel.RemovePhoto();
    }

    private StackPanel CreateIconGrid()
    {
        var gridStackPanel = new StackPanel
        {
            Spacing = IconTileSpacing,
        };
        IEnumerable<IconChoiceViewModel[]> iconRows = _viewModel.IconChoices
            .Chunk(IconsPerRow);
        foreach (IconChoiceViewModel[] iconRow in iconRows)
        {
            StackPanel rowStackPanel = CreateIconRow(iconRow);
            gridStackPanel.AddChild(rowStackPanel);
        }

        return gridStackPanel;
    }

    private StackPanel CreateIconRow(IReadOnlyList<IconChoiceViewModel> iconRow)
    {
        var rowStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = IconTileSpacing,
        };
        foreach (IconChoiceViewModel iconChoice in iconRow)
        {
            Panel tilePanel = CreateIconTile(iconChoice);
            rowStackPanel.AddChild(tilePanel);
        }

        return rowStackPanel;
    }

    private Panel CreateIconTile(IconChoiceViewModel iconChoice)
    {
        EventHandler selectIcon = (_, _) => _viewModel.SelectIcon(iconChoice.IconId);
        Button selectedButton = CreateIconButton(iconChoice, ButtonLookCatalog.Primary, selectIcon);
        selectedButton.SetBinding(nameof(IsVisible), nameof(IconChoiceViewModel.IsSelected));
        Button unselectedButton = CreateIconButton(iconChoice, ButtonLookCatalog.Secondary, selectIcon);
        unselectedButton.SetBinding(nameof(IsVisible), nameof(IconChoiceViewModel.IsUnselected));
        var tilePanel = new Panel
        {
            Width = IconTileSize,
            WidthUnits = DimensionUnitType.Absolute,
            Height = IconTileSize,
            HeightUnits = DimensionUnitType.Absolute,
            BindingContext = iconChoice,
        };
        tilePanel.AddChild(selectedButton);
        tilePanel.AddChild(unselectedButton);
        return tilePanel;
    }

    private static Button CreateIconButton(
        IconChoiceViewModel iconChoice,
        ButtonLook buttonLook,
        EventHandler selectIcon)
    {
        Button iconButton = ViewFactory.CreateUntranslatedButton(string.Empty, IconTileSize, IconTileSize);
        ButtonSkin.CreateAndAttach(iconButton, buttonLook);
        iconButton.BindingContext = iconChoice;
        iconButton.Visual.ExposeChildrenEvents = false;
        var iconImage = new AvatarView(IconImageSize, Palette.AvatarFill, NoRing)
        {
            IconId = iconChoice.IconId,
        };
        ViewFactory.CenterHorizontally(iconImage);
        ViewFactory.CenterVertically(iconImage);
        iconButton.AddChild(iconImage);
        iconButton.Click += selectIcon;
        return iconButton;
    }

    private StackPanel CreateLinkColumn()
    {
        Panel headerPanel = CreateLinkHeader();
        var columnStackPanel = new StackPanel
        {
            Spacing = ColumnSpacingY,
        };
        ViewFactory.SetFixedWidth(columnStackPanel, LinkColumnWidth);
        columnStackPanel.AddChild(headerPanel);
        foreach (LinkSlotViewModel slot in _viewModel.LinkSlots)
        {
            StackPanel slotStackPanel = CreateLinkSlot(slot);
            columnStackPanel.AddChild(slotStackPanel);
        }

        Button addButton = ViewFactory.CreateButton(
            nameof(Strings.ProfileEditAddLinkButton),
            LinkColumnWidth,
            LinkRowHeight);
        ButtonSkin.CreateAndAttach(addButton, ButtonLookCatalog.Secondary);
        addButton.SetBinding(nameof(IsEnabled), nameof(ProfileEditViewModel.CanAddLink));
        addButton.SetBinding(nameof(IsVisible), nameof(ProfileEditViewModel.IsBelowLinkLimit));
        addButton.Click += HandleAddLinkClick;
        Label limitLabel = ViewFactory.CreateToggledLabel(
            nameof(Strings.ProfileEditLinkLimit),
            nameof(ProfileEditViewModel.IsAtLinkLimit),
            TextStyleCatalog.Hint);
        columnStackPanel.AddChild(addButton);
        columnStackPanel.AddChild(limitLabel);
        return columnStackPanel;
    }

    private static Panel CreateLinkHeader()
    {
        Label captionLabel = ViewFactory.CreateLabel(
            nameof(Strings.ProfileEditLinksLabel),
            TextStyleCatalog.FieldLabel);
        Label countLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(ProfileEditViewModel.LinkCountText),
            TextStyleCatalog.Hint);
        countLabel.Anchor(Gum.Wireframe.Anchor.Right);
        var headerPanel = new Panel
        {
            Height = FitToChildren,
            HeightUnits = DimensionUnitType.RelativeToChildren,
        };
        ViewFactory.SetFixedWidth(headerPanel, LinkColumnWidth);
        headerPanel.AddChild(captionLabel);
        headerPanel.AddChild(countLabel);
        return headerPanel;
    }

    private StackPanel CreateLinkSlot(LinkSlotViewModel slot)
    {
        TextField linkTextField = _linkTextFields[slot.Position - ProfilePolicy.FirstLinkPosition];
        EventHandler removeLink = (_, _) => RemoveLink(slot.Position);
        Button removeButton = ViewFactory.CreateButton(
            nameof(Strings.ProfileEditRemoveLinkButton),
            RemoveButtonWidth,
            LinkRowHeight);
        ButtonSkin.CreateAndAttach(removeButton, ButtonLookCatalog.Secondary);
        removeButton.SetBinding(nameof(IsEnabled), nameof(LinkSlotViewModel.IsEditable));
        removeButton.Click += removeLink;
        var fieldStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = LinkFieldSpacing,
        };
        fieldStackPanel.AddChild(linkTextField);
        fieldStackPanel.AddChild(removeButton);
        Label errorLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(LinkSlotViewModel.ErrorText),
            TextStyleCatalog.FieldError,
            LinkColumnWidth);
        errorLabel.SetBinding(nameof(IsVisible), nameof(LinkSlotViewModel.HasError));
        var slotStackPanel = new StackPanel
        {
            Spacing = ScreenMetrics.FieldSpacing,
            BindingContext = slot,
        };
        slotStackPanel.SetBinding(nameof(IsVisible), nameof(LinkSlotViewModel.IsShown));
        slotStackPanel.AddChild(fieldStackPanel);
        slotStackPanel.AddChild(errorLabel);
        return slotStackPanel;
    }

    private void RemoveLink(int position)
    {
        _viewModel.RemoveLink(position);
        FocusLink(position);
    }

    private void HandleAddLinkClick(object? sender, EventArgs e)
    {
        _viewModel.AddLink();
        FocusLink(_viewModel.LinkCount);
    }

    private void FocusLink(int position)
    {
        int shownPosition = Math.Min(position, _viewModel.LinkCount);
        if (shownPosition < ProfilePolicy.FirstLinkPosition)
        {
            return;
        }

        TextField linkTextField = _linkTextFields[shownPosition - ProfilePolicy.FirstLinkPosition];
        linkTextField.IsFocused = true;
        linkTextField.CaretIndex = linkTextField.Text?.Length ?? 0;
    }

    private void FocusLinkToFix()
    {
        if (!_viewModel.IsOpen)
        {
            return;
        }

        LinkSlotViewModel? slotToFix = _viewModel.LinkSlots.FirstOrDefault(slot => slot.HasError);
        int position = slotToFix?.Position ?? ProfilePolicy.FirstLinkPosition;
        FocusLink(position);
    }

    private StackPanel CreateFooter()
    {
        Label noteLabel = ViewFactory.CreateLabel(
            nameof(Strings.ProfileEditIdentityNote),
            TextStyleCatalog.Hint,
            FooterNoteWidth);
        ViewFactory.CenterVertically(noteLabel);
        Button cancelButton = CreateDialogButton(nameof(Strings.CommonCancelButton), ButtonLookCatalog.Secondary);
        cancelButton.SetBinding(nameof(IsEnabled), nameof(ProfileEditViewModel.CanCancel));
        cancelButton.Click += HandleCancelClick;
        Button saveButton = ViewFactory.CreateBoundButton(
            nameof(ProfileEditViewModel.ConfirmButtonTextKey),
            DialogMetrics.ButtonWidth,
            DialogMetrics.ButtonHeight);
        ButtonSkin.CreateAndAttach(saveButton, ButtonLookCatalog.Primary);
        saveButton.SetBinding(nameof(IsEnabled), nameof(ProfileEditViewModel.CanConfirm));
        saveButton.Click += HandleSaveRequested;
        var footerStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = DialogMetrics.ButtonSpacing,
        };
        footerStackPanel.AddChild(noteLabel);
        footerStackPanel.AddChild(cancelButton);
        footerStackPanel.AddChild(saveButton);
        return footerStackPanel;
    }

    private void HandleCancelClick(object? sender, EventArgs e)
    {
        _viewModel.Cancel();
    }

    private async void HandleSaveRequested(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.Confirm();
            FocusLinkToFix();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The profile could not be sent because the connection is closed.", ex);
        }
    }

    private void HandleViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProfileEditViewModel.IsOpen) && !_viewModel.IsOpen)
        {
            _inputChain.ReleaseFocus();
        }

        if (e.PropertyName == nameof(ProfileEditViewModel.IsEditing) && _viewModel.IsEditing)
        {
            FocusLinkToFix();
        }

        if (e.PropertyName == nameof(ProfileEditViewModel.IsDiscardDialogOpen))
        {
            MoveFocusWithDiscardDialog();
        }
    }

    private void MoveFocusWithDiscardDialog()
    {
        if (_viewModel.IsDiscardDialogOpen)
        {
            _inputChain.ReleaseFocus();
            return;
        }

        FocusLinkToFix();
    }
}
