using System;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Microsoft.Xna.Framework;
using RenderingLibrary.Graphics;

namespace Bastion.Client.Screens.MainMenu;

public sealed class FindMatchButton : Button
{
    private const float HeroHeight = 78;
    private const float HeroRadius = 18;
    private const float IconSize = 50;
    private const float IconRadius = 14;
    private const float GlyphSize = 26;
    private const float SpinnerSize = 24;
    private const float PaddingX = 14;
    private const float TextX = 78;
    private const float TextSpacing = 3;
    private const float QueuedBorderWidth = 2;
    private const float QueuedEdge = 5;

    public FindMatchButton(MatchSearchViewModel matchSearchViewModel, float width)
    {
        ArgumentNullException.ThrowIfNull(matchSearchViewModel);

        Text = string.Empty;
        Width = width;
        Height = HeroHeight;
        HeightUnits = DimensionUnitType.Absolute;
        ButtonSkin.CreateAndAttach(this, ButtonLookCatalog.Hero);
        BindingContext = matchSearchViewModel;
        SetBinding(nameof(IsEnabled), nameof(MatchSearchViewModel.CanStartSearch));
        Visual.ExposeChildrenEvents = false;

        AddChild(CreateReadyContent(matchSearchViewModel));
        AddChild(CreateQueuedContent(matchSearchViewModel));
        AddChild(CreateUnavailableContent(matchSearchViewModel));
    }

    private static Panel CreateReadyContent(MatchSearchViewModel matchSearchViewModel)
    {
        SpriteRuntime pawnGlyph = CreatePawnGlyph(Palette.White);
        RectangleRuntime iconBox = CreateIconBox(Palette.HeroIconFill, pawnGlyph);
        Label titleLabel = ViewFactory.CreateLabel(nameof(Strings.MainMenuFindMatch), TextStyleCatalog.HeroTitle);
        return CreateContent(
            matchSearchViewModel,
            nameof(MatchSearchViewModel.CanStartSearch),
            iconBox,
            titleLabel,
            TextStyleCatalog.HeroDetail);
    }

    private static Panel CreateQueuedContent(MatchSearchViewModel matchSearchViewModel)
    {
        var spinner = new LoadingSpinner(SpinnerSize);
        ViewFactory.CenterHorizontally(spinner);
        ViewFactory.CenterVertically(spinner);
        RectangleRuntime iconBox = CreateIconBox(Palette.White, spinner.Visual);
        Label titleLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(MatchSearchViewModel.QueueTitle),
            TextStyleCatalog.HeroQueuedTitle);
        titleLabel.BindingContext = matchSearchViewModel;
        Panel contentPanel = CreateContent(
            matchSearchViewModel,
            nameof(MatchSearchViewModel.IsSearching),
            iconBox,
            titleLabel,
            TextStyleCatalog.HeroQueuedDetail);
        RectangleRuntime queuedSurface = CreateQueuedSurface();
        ShapeFactory.InsertBehindContent(contentPanel.Visual, queuedSurface);
        return contentPanel;
    }

    private static Panel CreateUnavailableContent(MatchSearchViewModel matchSearchViewModel)
    {
        SpriteRuntime pawnGlyph = CreatePawnGlyph(Palette.HeroUnavailableInk);
        RectangleRuntime iconBox = CreateIconBox(Palette.HeroUnavailableIconFill, pawnGlyph);
        Label titleLabel = ViewFactory.CreateLabel(
            nameof(Strings.MainMenuFindMatch),
            TextStyleCatalog.HeroUnavailableTitle);
        return CreateContent(
            matchSearchViewModel,
            nameof(MatchSearchViewModel.IsSearchUnavailable),
            iconBox,
            titleLabel,
            TextStyleCatalog.HeroUnavailableDetail);
    }

    private static Panel CreateContent(
        MatchSearchViewModel matchSearchViewModel,
        string visibilityProperty,
        RectangleRuntime iconBox,
        Label titleLabel,
        TextStyle detailStyle)
    {
        var contentPanel = new Panel
        {
            BindingContext = matchSearchViewModel,
        };
        contentPanel.Dock(Gum.Wireframe.Dock.Fill);
        contentPanel.SetBinding(nameof(IsVisible), visibilityProperty);
        contentPanel.Visual.Children.Add(iconBox);

        Label detailLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(MatchSearchViewModel.ChoiceText),
            detailStyle);
        detailLabel.BindingContext = matchSearchViewModel;
        var textColumnStackPanel = new StackPanel
        {
            X = TextX,
            Spacing = TextSpacing,
        };
        textColumnStackPanel.AddChild(titleLabel);
        textColumnStackPanel.AddChild(detailLabel);
        ViewFactory.CenterVertically(textColumnStackPanel);
        contentPanel.AddChild(textColumnStackPanel);
        return contentPanel;
    }

    private static RectangleRuntime CreateIconBox(Color fillColor, Gum.Wireframe.GraphicalUiElement glyph)
    {
        RectangleRuntime iconBox = ShapeFactory.CreateRounded(fillColor, IconRadius);
        iconBox.Anchor(Gum.Wireframe.Anchor.Left);
        iconBox.X = PaddingX;
        iconBox.Width = IconSize;
        iconBox.WidthUnits = DimensionUnitType.Absolute;
        iconBox.Height = IconSize;
        iconBox.HeightUnits = DimensionUnitType.Absolute;
        iconBox.Children.Add(glyph);
        return iconBox;
    }

    private static SpriteRuntime CreatePawnGlyph(Color tint)
    {
        return new SpriteRuntime
        {
            Texture = IconCatalog.Pawn,
            Color = tint,
            Width = GlyphSize,
            WidthUnits = DimensionUnitType.Absolute,
            Height = GlyphSize,
            HeightUnits = DimensionUnitType.Absolute,
            XOrigin = HorizontalAlignment.Center,
            XUnits = GeneralUnitType.PixelsFromMiddle,
            YOrigin = VerticalAlignment.Center,
            YUnits = GeneralUnitType.PixelsFromMiddle,
        };
    }

    private static RectangleRuntime CreateQueuedSurface()
    {
        RectangleRuntime queuedSurface = ShapeFactory.CreateRounded(Palette.HeroQueued, HeroRadius);
        queuedSurface.UseGradient = true;
        queuedSurface.Color2 = Palette.HeroQueuedEnd;
        queuedSurface.GradientY2 = ShapeFactory.FullPercentage;
        queuedSurface.GradientY2Units = GeneralUnitType.Percentage;
        queuedSurface.StrokeColor = Palette.Wood;
        queuedSurface.StrokeWidth = QueuedBorderWidth;
        queuedSurface.HasDropshadow = true;
        queuedSurface.DropshadowColor = Palette.Wood;
        queuedSurface.DropshadowOffsetY = QueuedEdge;
        queuedSurface.DropshadowBlur = 0;
        return queuedSurface;
    }
}
