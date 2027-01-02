using System;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.Forms.Controls;

namespace Bastion.Client.Screens.Login;

public sealed class ServerFailureDialogView : DialogCard
{
    public ServerFailureDialogView(EventHandler retryHandler, EventHandler acceptHandler)
    {
        ArgumentNullException.ThrowIfNull(retryHandler);
        ArgumentNullException.ThrowIfNull(acceptHandler);

        Anchor(Gum.Wireframe.Anchor.Center);
        Label titleLabel = ViewFactory.CreateBoundLabel(
            nameof(LoginViewModel.DialogTitleKey),
            TextStyleCatalog.DialogTitle,
            DialogMetrics.ContentWidth);
        Label messageLabel = ViewFactory.CreateBoundLabel(
            nameof(LoginViewModel.DialogMessageKey),
            TextStyleCatalog.DialogMessage,
            DialogMetrics.ContentWidth);
        StackPanel buttonsStackPanel = CreateButtons(retryHandler, acceptHandler);
        Content.AddChild(titleLabel);
        Content.AddChild(messageLabel);
        Content.AddChild(buttonsStackPanel);
    }

    private StackPanel CreateButtons(EventHandler retryHandler, EventHandler acceptHandler)
    {
        Button retryButton = CreateDialogButton(nameof(Strings.CommonRetryButton), ButtonLookCatalog.Primary);
        retryButton.SetBinding(nameof(IsVisible), nameof(LoginViewModel.CanRetry));
        retryButton.Click += retryHandler;

        Button acceptButton = CreateDialogButton(nameof(Strings.CommonAcceptButton), ButtonLookCatalog.Secondary);
        acceptButton.Click += acceptHandler;

        var rowStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = DialogMetrics.ButtonSpacing,
        };
        rowStackPanel.AddChild(retryButton);
        rowStackPanel.AddChild(acceptButton);
        return rowStackPanel;
    }
}
