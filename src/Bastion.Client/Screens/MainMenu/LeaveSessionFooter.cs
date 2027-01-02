using System;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.Forms.Controls;

namespace Bastion.Client.Screens.MainMenu;

public sealed class LeaveSessionFooter : StackPanel
{
    private const float ButtonWidth = 180;
    private const float ButtonHeight = 44;
    private const float FooterSpacing = 12;

    private readonly MainMenuViewModel _viewModel;

    public LeaveSessionFooter(MainMenuViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        _viewModel = viewModel;
        Spacing = FooterSpacing;
        if (viewModel.IsGuest)
        {
            Label guestWarningLabel = ViewFactory.CreateLabel(
                nameof(Strings.GuestExitMessage),
                TextStyleCatalog.BadgeNote);
            ViewFactory.CenterHorizontally(guestWarningLabel);
            AddChild(guestWarningLabel);
        }

        Button leaveButton = ViewFactory.CreateButton(viewModel.LeaveSessionKey, ButtonWidth, ButtonHeight);
        ButtonSkin.CreateAndAttach(leaveButton, ButtonLookCatalog.Secondary);
        ViewFactory.CenterHorizontally(leaveButton);
        leaveButton.Click += HandleLeaveClick;
        AddChild(leaveButton);
    }

    private void HandleLeaveClick(object? sender, EventArgs e)
    {
        _viewModel.LeaveSession();
    }
}
