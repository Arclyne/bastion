using System;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.Forms.Controls;

namespace Bastion.Client.Screens.MainMenu.Profile;

public sealed class OpenLinkDialogView : DialogCard
{
    private readonly OpenLinkDialogViewModel _linkDialog;

    public OpenLinkDialogView(OpenLinkDialogViewModel linkDialog)
    {
        ArgumentNullException.ThrowIfNull(linkDialog);

        _linkDialog = linkDialog;
        BindingContext = linkDialog;
        Anchor(Gum.Wireframe.Anchor.Center);
        Label titleLabel = ViewFactory.CreateLabel(
            nameof(Strings.PlayerCardOpenLinkTitle),
            TextStyleCatalog.DialogTitle);
        Label messageLabel = ViewFactory.CreateLabel(
            nameof(Strings.PlayerCardOpenLinkMessage),
            TextStyleCatalog.DialogMessage,
            DialogMetrics.ContentWidth);
        Label addressLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(OpenLinkDialogViewModel.Address),
            TextStyleCatalog.DialogMessage,
            DialogMetrics.ContentWidth);
        Label errorLabel = CreateError();
        StackPanel buttonsStackPanel = CreateButtons();
        Content.AddChild(titleLabel);
        Content.AddChild(messageLabel);
        Content.AddChild(addressLabel);
        Content.AddChild(errorLabel);
        Content.AddChild(buttonsStackPanel);
    }

    private static Label CreateError()
    {
        Label errorLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(OpenLinkDialogViewModel.ErrorText),
            TextStyleCatalog.FieldError,
            DialogMetrics.ContentWidth);
        errorLabel.SetBinding(nameof(IsVisible), nameof(OpenLinkDialogViewModel.HasError));
        return errorLabel;
    }

    private StackPanel CreateButtons()
    {
        Button cancelButton = CreateDialogButton(nameof(Strings.CommonCancelButton), ButtonLookCatalog.Secondary);
        cancelButton.Click += HandleCancelClick;

        Button openButton = CreateDialogButton(nameof(Strings.PlayerCardOpenLinkOpen), ButtonLookCatalog.Primary);
        openButton.Click += HandleOpenClick;

        var rowStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = DialogMetrics.ButtonSpacing,
        };
        rowStackPanel.AddChild(cancelButton);
        rowStackPanel.AddChild(openButton);
        return rowStackPanel;
    }

    private void HandleCancelClick(object? sender, EventArgs e)
    {
        _linkDialog.Close();
    }

    private void HandleOpenClick(object? sender, EventArgs e)
    {
        _linkDialog.Confirm();
    }
}
