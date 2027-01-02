using System;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Rooms.Settings;

public sealed class RoomSettingsSheetView : DialogCard
{
    private const float StepperSize = 42;
    private const float StepperValueWidth = 64;
    private const float StepperSpacing = 8;
    private const float StepperRadius = 12;
    private const float StepperBorderWidth = 1.8f;
    private const float WallsRowSpacing = 14;

    private const float WallsHintWidth =
        DialogMetrics.ContentWidth - (StepperSize * 2) - StepperValueWidth - (StepperSpacing * 2) - WallsRowSpacing;

    private const float NoticePadding = 10;
    private const float NoticeRadius = 12;
    private const int SideCount = 2;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(RoomSettingsSheetView));

    private readonly PrivateRoomViewModel _room;
    private readonly RoomSettingsSheetViewModel _sheet;

    public RoomSettingsSheetView(PrivateRoomViewModel room)
    {
        ArgumentNullException.ThrowIfNull(room);

        _room = room;
        _sheet = room.Sheet;
        BindingContext = room.Sheet;
        Anchor(Gum.Wireframe.Anchor.Center);
        Label titleLabel = ViewFactory.CreateBoundLabel(
            nameof(RoomSettingsSheetViewModel.TitleKey),
            TextStyleCatalog.DialogTitle,
            DialogMetrics.ContentWidth);
        Content.AddChild(titleLabel);
        Content.AddChild(CreateChallengeHint());
        Content.AddChild(ViewFactory.CreateLabel(nameof(Strings.RoomModeLabel), TextStyleCatalog.FieldLabel));
        Content.AddChild(CreateModes());
        Content.AddChild(ViewFactory.CreateLabel(nameof(Strings.RoomWallsLabel), TextStyleCatalog.FieldLabel));
        Content.AddChild(CreateWalls());
        Content.AddChild(ViewFactory.CreateLabel(nameof(Strings.RoomClockLabel), TextStyleCatalog.FieldLabel));
        Content.AddChild(CreateClocks());
        Content.AddChild(CreateMembersNotice());
        Content.AddChild(ViewFactory.CreateLabel(nameof(Strings.RoomFriendly), TextStyleCatalog.RoomFriendly));
        Content.AddChild(CreateError());
        Content.AddChild(CreateButtons());
    }

    private StackPanel CreateModes()
    {
        StackPanel rowStackPanel = OptionCardFactory.CreateRow();
        foreach (RoomModeOptionViewModel option in _sheet.Modes)
        {
            Button modeCard = OptionCardFactory.CreateModeCard(option, () => _sheet.SelectMode(option.Mode));
            rowStackPanel.AddChild(modeCard);
        }

        return rowStackPanel;
    }

    private StackPanel CreateWalls()
    {
        var rowStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = WallsRowSpacing,
        };
        var stepperStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = StepperSpacing,
        };
        Button decreaseButton = CreateStepperButton(
            nameof(Strings.RoomMinus),
            nameof(RoomSettingsSheetViewModel.CanDecreaseWalls));
        decreaseButton.Click += (_, _) => _sheet.DecreaseWalls();
        Button increaseButton = CreateStepperButton(
            nameof(Strings.RoomPlus),
            nameof(RoomSettingsSheetViewModel.CanIncreaseWalls));
        increaseButton.Click += (_, _) => _sheet.IncreaseWalls();
        stepperStackPanel.AddChild(decreaseButton);
        stepperStackPanel.AddChild(CreateStepperValue());
        stepperStackPanel.AddChild(increaseButton);
        Label hintLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(RoomSettingsSheetViewModel.WallsHintText),
            TextStyleCatalog.Hint,
            WallsHintWidth);
        ViewFactory.CenterVertically(hintLabel);
        rowStackPanel.AddChild(stepperStackPanel);
        rowStackPanel.AddChild(hintLabel);
        return rowStackPanel;
    }

    private static Button CreateStepperButton(string textKey, string enabledProperty)
    {
        Button button = ViewFactory.CreateButton(textKey, StepperSize, StepperSize);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Secondary);
        button.SetBinding(nameof(IsEnabled), enabledProperty);
        return button;
    }

    private static Panel CreateStepperValue()
    {
        var valuePanel = new Panel
        {
            Width = StepperValueWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Height = StepperSize,
            HeightUnits = DimensionUnitType.Absolute,
        };
        RectangleRuntime background = ShapeFactory.CreateRounded(Palette.Card, StepperRadius);
        background.StrokeColor = Palette.Border;
        background.StrokeWidth = StepperBorderWidth;
        ShapeFactory.InsertBehindContent(valuePanel.Visual, background);
        Label valueLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(RoomSettingsSheetViewModel.WallsText),
            TextStyleCatalog.RoomStepperValue);
        ViewFactory.CenterHorizontally(valueLabel);
        ViewFactory.CenterVertically(valueLabel);
        valuePanel.AddChild(valueLabel);
        return valuePanel;
    }

    private StackPanel CreateClocks()
    {
        StackPanel rowStackPanel = OptionCardFactory.CreateRow();
        foreach (RoomClockOptionViewModel clock in _sheet.Clocks)
        {
            Button clockButton = OptionCardFactory.CreateClockButton(clock, () => _sheet.SelectClock(clock.Minutes));
            rowStackPanel.AddChild(clockButton);
        }

        return rowStackPanel;
    }

    private static Panel CreateMembersNotice()
    {
        var noticePanel = new Panel
        {
            Width = DialogMetrics.ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Height = NoticePadding * SideCount,
            HeightUnits = DimensionUnitType.RelativeToChildren,
        };
        noticePanel.SetBinding(nameof(IsVisible), nameof(RoomSettingsSheetViewModel.HasMembersNotice));
        RectangleRuntime background = ShapeFactory.CreateRounded(Palette.WarningSoft, NoticeRadius);
        ShapeFactory.InsertBehindContent(noticePanel.Visual, background);
        Label messageLabel = ViewFactory.CreateLabel(nameof(Strings.RoomMembersNotice), TextStyleCatalog.NoticeMessage);
        ViewFactory.SetFixedWidth(messageLabel, DialogMetrics.ContentWidth - (NoticePadding * SideCount));
        messageLabel.X = NoticePadding;
        messageLabel.Y = NoticePadding;
        noticePanel.AddChild(messageLabel);
        return noticePanel;
    }

    private static Label CreateChallengeHint()
    {
        Label hintLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(RoomSettingsSheetViewModel.ChallengeHintText),
            TextStyleCatalog.Hint,
            DialogMetrics.ContentWidth);
        hintLabel.SetBinding(nameof(IsVisible), nameof(RoomSettingsSheetViewModel.IsChallenging));
        return hintLabel;
    }

    private static Label CreateError()
    {
        Label errorLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(RoomSettingsSheetViewModel.ErrorText),
            TextStyleCatalog.FieldError,
            DialogMetrics.ContentWidth);
        errorLabel.SetBinding(nameof(IsVisible), nameof(RoomSettingsSheetViewModel.HasError));
        return errorLabel;
    }

    private StackPanel CreateButtons()
    {
        Button cancelButton = CreateDialogButton(nameof(Strings.RoomCancel), ButtonLookCatalog.Secondary);
        cancelButton.SetBinding(nameof(IsEnabled), nameof(RoomSettingsSheetViewModel.CanConfirm));
        cancelButton.Click += HandleCancelClick;
        Button confirmButton = ViewFactory.CreateBoundButton(
            nameof(RoomSettingsSheetViewModel.ConfirmKey),
            DialogMetrics.ButtonWidth,
            DialogMetrics.ButtonHeight);
        ButtonSkin.CreateAndAttach(confirmButton, ButtonLookCatalog.Primary);
        confirmButton.SetBinding(nameof(IsEnabled), nameof(RoomSettingsSheetViewModel.CanConfirm));
        confirmButton.Click += HandleConfirmClick;
        var rowStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = DialogMetrics.ButtonSpacing,
        };
        rowStackPanel.AddChild(cancelButton);
        rowStackPanel.AddChild(confirmButton);
        return rowStackPanel;
    }

    private void HandleCancelClick(object? sender, EventArgs e)
    {
        _sheet.Cancel();
    }

    private async void HandleConfirmClick(object? sender, EventArgs e)
    {
        try
        {
            await _room.ConfirmSheet();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The room settings could not be sent because the connection is closed.", ex);
        }
    }
}
