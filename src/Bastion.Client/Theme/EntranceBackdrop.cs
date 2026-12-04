using System;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Wireframe;
using RenderingLibrary.Graphics;

namespace Bastion.Client.Theme;

public static class EntranceBackdrop
{
    private const float StrongVeilStart = 0;
    private const float SoftVeilStart = 40;
    private const float VeilEnd = 58;
    private const float FadeWidth = VeilEnd - SoftVeilStart;

    public static void Apply(GraphicalUiElement screen)
    {
        ArgumentNullException.ThrowIfNull(screen);

        SpriteRuntime board = CreateBoard();
        RectangleRuntime strongVeil = CreateVeil(StrongVeilStart, SoftVeilStart);
        strongVeil.FillColor = Palette.EntranceVeilStrong;
        strongVeil.Color2 = Palette.EntranceVeilSoft;
        RectangleRuntime fadingVeil = CreateVeil(SoftVeilStart, FadeWidth);
        fadingVeil.FillColor = Palette.EntranceVeilSoft;
        fadingVeil.Color2 = Palette.EntranceVeilClear;
        ShapeFactory.InsertBehindContent(screen, board, strongVeil, fadingVeil);
    }

    private static SpriteRuntime CreateBoard()
    {
        return new SpriteRuntime
        {
            Texture = EntranceArt.Board,
            Height = ShapeFactory.FullPercentage,
            HeightUnits = DimensionUnitType.PercentageOfParent,
            Width = ShapeFactory.FullPercentage,
            WidthUnits = DimensionUnitType.MaintainFileAspectRatio,
            XOrigin = HorizontalAlignment.Right,
            XUnits = GeneralUnitType.PixelsFromLarge,
        };
    }

    private static RectangleRuntime CreateVeil(float x, float width)
    {
        var veil = new RectangleRuntime
        {
            IsFilled = true,
            StrokeWidth = 0,
            UseGradient = true,
            GradientX2 = ShapeFactory.FullPercentage,
            GradientX2Units = GeneralUnitType.Percentage,
            X = x,
            XUnits = GeneralUnitType.Percentage,
            Width = width,
            WidthUnits = DimensionUnitType.PercentageOfParent,
            Height = ShapeFactory.FullPercentage,
            HeightUnits = DimensionUnitType.PercentageOfParent,
        };
        return veil;
    }
}
