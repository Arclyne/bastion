using System;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.Forms.Controls;
using log4net;

namespace Bastion.Client.Screens.MainMenu;

public sealed class PresenceDialogView : DialogCard
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(PresenceDialogView));

    private readonly MatchSearchViewModel _viewModel;

    public PresenceDialogView(MatchSearchViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        _viewModel = viewModel;
        Anchor(Gum.Wireframe.Anchor.Center);
        Label titleLabel = ViewFactory.CreateLabel(
            nameof(Strings.MatchSearchPresenceTitle),
            TextStyleCatalog.DialogTitle);
        Label messageLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(MatchSearchViewModel.PresenceMessage),
            TextStyleCatalog.DialogMessage,
            DialogMetrics.ContentWidth);
        Label errorLabel = ViewFactory.CreateBoundLabel(
            nameof(MatchSearchViewModel.PresenceErrorKey),
            TextStyleCatalog.FieldError,
            DialogMetrics.ContentWidth);
        errorLabel.SetBinding(nameof(IsVisible), nameof(MatchSearchViewModel.HasPresenceError));
        Button confirmButton = CreateWideButton(nameof(Strings.MatchSearchPresenceConfirmButton), HandleConfirmClick);
        confirmButton.SetBinding(nameof(IsEnabled), nameof(MatchSearchViewModel.CanConfirmPresence));
        Content.AddChild(titleLabel);
        Content.AddChild(messageLabel);
        Content.AddChild(errorLabel);
        Content.AddChild(confirmButton);
    }

    private async void HandleConfirmClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.ConfirmPresence();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The presence could not be confirmed because the connection is closed.", ex);
        }
    }
}
