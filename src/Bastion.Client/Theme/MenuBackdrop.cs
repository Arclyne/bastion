using System;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Wireframe;

namespace Bastion.Client.Theme;

public static class MenuBackdrop
{
    private const float TopVeilStart = 0;
    private const float TopVeilHeight = 18;
    private const float BottomVeilStart = 80;
    private const float BottomVeilHeight = ShapeFactory.FullPercentage - BottomVeilStart;

    public static void Apply(GraphicalUiElement screen)
    {
        ArgumentNullException.ThrowIfNull(screen);

        RectangleRuntime topVeil = CreateVeil(TopVeilStart, TopVeilHeight);
        topVeil.FillColor = Palette.MenuVeilTop;
        topVeil.Color2 = Palette.EntranceVeilClear;
        RectangleRuntime bottomVeil = CreateVeil(BottomVeilStart, BottomVeilHeight);
        bottomVeil.FillColor = Palette.MenuVeilBottomClear;
        bottomVeil.Color2 = Palette.MenuVeilBottom;
        ShapeFactory.InsertBehindContent(screen, topVeil, bottomVeil);
    }

    private static RectangleRuntime CreateVeil(float y, float height)
    {
        var veil = new RectangleRuntime
        {
            IsFilled = true,
            StrokeWidth = 0,
            UseGradient = true,
            GradientY2 = ShapeFactory.FullPercentage,
            GradientY2Units = GeneralUnitType.Percentage,
            Y = y,
            YUnits = GeneralUnitType.Percentage,
            Width = ShapeFactory.FullPercentage,
            WidthUnits = DimensionUnitType.PercentageOfParent,
            Height = height,
            HeightUnits = DimensionUnitType.PercentageOfParent,
        };
        return veil;
    }
}
