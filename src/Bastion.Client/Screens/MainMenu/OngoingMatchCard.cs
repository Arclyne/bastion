using System;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;

namespace Bastion.Client.Screens.MainMenu;

public sealed class OngoingMatchCard : Panel
{
    private const float CardHeight = 68;
    private const float CardRadius = 18;
    private const float PaddingX = 14;
    private const float TextSpacing = 12;
    private const float ButtonWidth = 172;
    private const float ButtonHeight = 44;
    private const int HorizontalSideCount = 2;

    public OngoingMatchCard(MainMenuViewModel viewModel, float width, EventHandler handleReturn)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(handleReturn);

        BindingContext = viewModel;
        Width = width;
        WidthUnits = DimensionUnitType.Absolute;
        Height = CardHeight;
        HeightUnits = DimensionUnitType.Absolute;
        SetBinding(nameof(IsVisible), nameof(MainMenuViewModel.HasOngoingMatch));
        RectangleRuntime background = ShapeFactory.CreateRounded(Palette.RejoinSoft, CardRadius);
        ShapeFactory.InsertBehindContent(Visual, background);
        Label titleLabel = CreateTitle(width);
        Button returnButton = CreateReturnButton();
        returnButton.Click += handleReturn;
        AddChild(titleLabel);
        AddChild(returnButton);
    }

    private static Label CreateTitle(float cardWidth)
    {
        float titleWidth = cardWidth - (PaddingX * HorizontalSideCount) - TextSpacing - ButtonWidth;
        Label titleLabel = ViewFactory.CreateLabel(
            nameof(Strings.OngoingMatchTitle),
            TextStyleCatalog.SearchToastTitle,
            titleWidth);
        titleLabel.X = PaddingX;
        ViewFactory.CenterVertically(titleLabel);
        return titleLabel;
    }

    private static Button CreateReturnButton()
    {
        Button returnButton = ViewFactory.CreateButton(
            nameof(Strings.OngoingMatchReturnButton),
            ButtonWidth,
            ButtonHeight);
        ButtonSkin.CreateAndAttach(returnButton, ButtonLookCatalog.Primary);
        returnButton.Anchor(Gum.Wireframe.Anchor.Right);
        returnButton.X = -PaddingX;
        return returnButton;
    }
}
