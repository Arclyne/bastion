using System;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.Forms.Controls;

namespace Bastion.Client.Screens.MainMenu;

public sealed class OngoingMatchDialogView : DialogCard
{
    private readonly MainMenuViewModel _viewModel;

    public OngoingMatchDialogView(MainMenuViewModel viewModel, EventHandler handleReturn)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(handleReturn);

        _viewModel = viewModel;
        BindingContext = viewModel;
        Anchor(Gum.Wireframe.Anchor.Center);
        Label titleLabel = ViewFactory.CreateLabel(nameof(Strings.OngoingMatchTitle), TextStyleCatalog.DialogTitle);
        Label messageLabel = ViewFactory.CreateLabel(
            nameof(Strings.OngoingMatchDialogMessage),
            TextStyleCatalog.DialogMessage,
            DialogMetrics.ContentWidth);
        StackPanel choicesStackPanel = CreateChoices(handleReturn);
        Content.AddChild(titleLabel);
        Content.AddChild(messageLabel);
        Content.AddChild(choicesStackPanel);
    }

    private StackPanel CreateChoices(EventHandler handleReturn)
    {
        Button acceptButton = CreateDialogButton(nameof(Strings.CommonAcceptButton), ButtonLookCatalog.Secondary);
        acceptButton.Click += HandleAcceptClick;
        Button returnButton = CreateDialogButton(
            nameof(Strings.OngoingMatchReturnButton),
            ButtonLookCatalog.Primary);
        returnButton.Click += handleReturn;
        var choicesStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = DialogMetrics.ButtonSpacing,
        };
        choicesStackPanel.AddChild(acceptButton);
        choicesStackPanel.AddChild(returnButton);
        return choicesStackPanel;
    }

    private void HandleAcceptClick(object? sender, EventArgs e)
    {
        _viewModel.CloseOngoingMatchDialog();
    }
}
