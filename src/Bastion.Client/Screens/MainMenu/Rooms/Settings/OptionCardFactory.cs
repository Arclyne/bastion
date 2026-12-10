using System;
using Bastion.Client.Theme;
using Gum.Forms.Controls;
using Gum.GueDeriving;

namespace Bastion.Client.Screens.MainMenu.Rooms.Settings;

public static class OptionCardFactory
{
    private const float OptionSpacing = 10;
    private const int OptionsPerRow = 3;
    private const float OptionGaps = OptionSpacing * (OptionsPerRow - 1);
    private const float OptionWidth = (DialogMetrics.ContentWidth - OptionGaps) / OptionsPerRow;
    private const float ModeHeight = 78;
    private const float ModePaddingX = 12;
    private const float ModePaddingTop = 10;
    private const float ModeTextSpacing = 3;
    private const float OptionRadius = 14;
    private const float SelectedBorderWidth = 2.5f;
    private const float ClockHeight = 42;
    private const float ClockRadius = 12;

    public static StackPanel CreateRow()
    {
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = OptionSpacing,
        };
    }

    public static Button CreateModeCard(RoomModeOptionViewModel option, Action selectMode)
    {
        ArgumentNullException.ThrowIfNull(option);
        ArgumentNullException.ThrowIfNull(selectMode);

        Button button = ViewFactory.CreateButton(string.Empty, OptionWidth, ModeHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Secondary);
        button.BindingContext = option;
        button.SetBinding(nameof(Button.IsEnabled), nameof(RoomModeOptionViewModel.IsAvailable));
        button.Visual.ExposeChildrenEvents = false;
        Panel selectedPanel = CreateSelectedFrame(nameof(RoomModeOptionViewModel.IsSelected));
        var textStackPanel = new StackPanel
        {
            X = ModePaddingX,
            Y = ModePaddingTop,
            Spacing = ModeTextSpacing,
        };
        textStackPanel.AddChild(ViewFactory.CreateUntranslatedLabel(option.NameText, TextStyleCatalog.RoomModeName));
        textStackPanel.AddChild(ViewFactory.CreateUntranslatedLabel(
            option.DetailText,
            TextStyleCatalog.RoomModeDetail));
        textStackPanel.AddChild(ViewFactory.CreateBoundUntranslatedLabel(
            nameof(RoomModeOptionViewModel.CaptionText),
            TextStyleCatalog.RoomModeCaption));
        button.AddChild(selectedPanel);
        button.AddChild(textStackPanel);
        button.Click += (_, _) => selectMode();
        return button;
    }

    public static Button CreateClockButton(RoomClockOptionViewModel clock, Action selectClock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(selectClock);

        Button button = ViewFactory.CreateButton(string.Empty, OptionWidth, ClockHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Secondary);
        button.BindingContext = clock;
        button.Visual.ExposeChildrenEvents = false;
        var selectedPanel = new Panel();
        selectedPanel.Dock(Gum.Wireframe.Dock.Fill);
        selectedPanel.SetBinding(nameof(Panel.IsVisible), nameof(RoomClockOptionViewModel.IsSelected));
        RectangleRuntime fill = ShapeFactory.CreateRounded(Palette.Accent, ClockRadius);
        ShapeFactory.InsertBehindContent(selectedPanel.Visual, fill);
        selectedPanel.AddChild(CreateCenteredText(clock.Text, TextStyleCatalog.RoomClockSelected));
        Label idleLabel = CreateCenteredText(clock.Text, TextStyleCatalog.RoomClockIdle);
        idleLabel.SetBinding(nameof(Label.IsVisible), nameof(RoomClockOptionViewModel.IsIdle));
        button.AddChild(selectedPanel);
        button.AddChild(idleLabel);
        button.Click += (_, _) => selectClock();
        return button;
    }

    private static Panel CreateSelectedFrame(string visibilityProperty)
    {
        var framePanel = new Panel();
        framePanel.Dock(Gum.Wireframe.Dock.Fill);
        framePanel.SetBinding(nameof(Panel.IsVisible), visibilityProperty);
        RectangleRuntime frame = ShapeFactory.CreateRounded(Palette.RejoinSoft, OptionRadius);
        frame.StrokeColor = Palette.Accent;
        frame.StrokeWidth = SelectedBorderWidth;
        ShapeFactory.InsertBehindContent(framePanel.Visual, frame);
        return framePanel;
    }

    private static Label CreateCenteredText(string text, TextStyle style)
    {
        Label label = ViewFactory.CreateUntranslatedLabel(text, style);
        ViewFactory.CenterHorizontally(label);
        ViewFactory.CenterVertically(label);
        return label;
    }
}
