using System;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.Forms.Controls;
using Gum.GueDeriving;

namespace Bastion.Client.Screens.Matches.Connection;

public sealed class LostConnectionOverlay : Panel
{
    private const float ButtonWidth = 180;
    private const float ButtonHeight = 44;

    private readonly MatchConnectionViewModel _viewModel;

    public LostConnectionOverlay(MatchConnectionViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        _viewModel = viewModel;
        BindingContext = viewModel;
        this.Dock(Gum.Wireframe.Dock.Fill);
        SetBinding(nameof(IsVisible), nameof(MatchConnectionViewModel.IsReconnecting));
        RectangleRuntime veil = ShapeFactory.CreateRounded(Palette.Overlay, radius: 0);
        ShapeFactory.InsertBehindContent(Visual, veil);
        Label[] lines =
        [
            ViewFactory.CreateLabel(nameof(Strings.LostConnectionTitle), TextStyleCatalog.BadgeTitle),
            ViewFactory.CreateLabel(nameof(Strings.LostConnectionDetail), TextStyleCatalog.BadgeDetail),
            ViewFactory.CreateBoundUntranslatedLabel(
                nameof(MatchConnectionViewModel.OwnAbsenceText),
                TextStyleCatalog.BadgeNote),
        ];
        var badge = new ConnectionBadge(IconCatalog.LostConnection, Palette.ErrorSoft, lines);
        Button menuButton = CreateMenuButton();
        badge.AddFooter(menuButton);
        badge.Anchor(Gum.Wireframe.Anchor.Center);
        AddChild(badge);
    }

    private Button CreateMenuButton()
    {
        Button menuButton = ViewFactory.CreateButton(nameof(Strings.MatchGoToMenuButton), ButtonWidth, ButtonHeight);
        ButtonSkin.CreateAndAttach(menuButton, ButtonLookCatalog.Secondary);
        menuButton.SetBinding(nameof(IsVisible), nameof(MatchConnectionViewModel.CanLeaveForMenu));
        menuButton.Click += HandleMenuClick;
        return menuButton;
    }

    private void HandleMenuClick(object? sender, EventArgs e)
    {
        _viewModel.GoToMenu();
    }
}
