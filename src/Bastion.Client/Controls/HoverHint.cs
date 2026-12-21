using System;
using Bastion.Client.Screens;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;

namespace Bastion.Client.Controls;

public sealed class HoverHint : Panel
{
    private const float PaddingX = 11;
    private const float PaddingY = 6;
    private const float Radius = 10;

    public HoverHint(string textKey)
    {
        ArgumentNullException.ThrowIfNull(textKey);

        Width = PaddingX;
        WidthUnits = DimensionUnitType.RelativeToChildren;
        Height = PaddingY;
        HeightUnits = DimensionUnitType.RelativeToChildren;
        Label hintLabel = ViewFactory.CreateLabel(textKey, TextStyleCatalog.HoverHint);
        hintLabel.X = PaddingX;
        hintLabel.Y = PaddingY;
        AddChild(hintLabel);
        RectangleRuntime surface = ShapeFactory.CreateRounded(Palette.Ink, Radius);
        ShapeFactory.InsertBehindContent(Visual, surface);
        IsVisible = false;
    }
}
