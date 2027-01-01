using System;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.Forms.Controls;

namespace Bastion.Client.Screens.MainMenu.History;

public sealed class RivalPickerView : DialogCard
{
    private readonly RivalPickerViewModel _rivalPicker;

    public RivalPickerView(RivalPickerViewModel rivalPicker)
    {
        ArgumentNullException.ThrowIfNull(rivalPicker);

        _rivalPicker = rivalPicker;
        BindingContext = rivalPicker;
        Anchor(Gum.Wireframe.Anchor.Center);
        Label titleLabel = ViewFactory.CreateLabel(
            nameof(Strings.RivalPickerTitle),
            TextStyleCatalog.DialogTitle,
            DialogMetrics.ContentWidth);
        Content.AddChild(titleLabel);
        foreach (RivalOptionViewModel option in rivalPicker.Options)
        {
            Button optionButton = CreateOption(option);
            Content.AddChild(optionButton);
        }

        Button cancelButton = ViewFactory.CreateButton(
            nameof(Strings.CommonCancelButton),
            DialogMetrics.ContentWidth,
            DialogMetrics.ButtonHeight);
        ButtonSkin.CreateAndAttach(cancelButton, ButtonLookCatalog.Plain);
        cancelButton.Click += HandleCancelClick;
        Content.AddChild(cancelButton);
    }

    private Button CreateOption(RivalOptionViewModel option)
    {
        Button optionButton = ViewFactory.CreateBoundUntranslatedButton(
            nameof(RivalOptionViewModel.DisplayName),
            DialogMetrics.ContentWidth,
            DialogMetrics.ButtonHeight);
        ButtonSkin.CreateAndAttach(optionButton, ButtonLookCatalog.Secondary);
        optionButton.BindingContext = option;
        optionButton.SetBinding(nameof(IsVisible), nameof(RivalOptionViewModel.IsShown));
        optionButton.Click += (_, _) => _rivalPicker.Choose(option);
        return optionButton;
    }

    private void HandleCancelClick(object? sender, EventArgs e)
    {
        _rivalPicker.Cancel();
    }
}
