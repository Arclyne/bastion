using System;
using Bastion.Client.Theme;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Microsoft.Xna.Framework.Graphics;
using RenderingLibrary.Graphics;

namespace Bastion.Client.Controls;

public sealed class IconPillButton : Button
{
    private const float IconSize = 24;

    public IconPillButton(Texture2D icon, string hintKey, float size)
    {
        ArgumentNullException.ThrowIfNull(icon);
        ArgumentNullException.ThrowIfNull(hintKey);

        Text = string.Empty;
        Width = size;
        WidthUnits = DimensionUnitType.Absolute;
        Height = size;
        HeightUnits = DimensionUnitType.Absolute;
        ButtonSkin.CreateAndAttach(this, ButtonLookCatalog.Pill);
        var iconSprite = new SpriteRuntime
        {
            Texture = icon,
            Width = IconSize,
            WidthUnits = DimensionUnitType.Absolute,
            Height = IconSize,
            HeightUnits = DimensionUnitType.Absolute,
            XOrigin = HorizontalAlignment.Center,
            XUnits = GeneralUnitType.PixelsFromMiddle,
            YOrigin = VerticalAlignment.Center,
            YUnits = GeneralUnitType.PixelsFromMiddle,
        };
        Visual.Children.Add(iconSprite);
        Hint = new HoverHint(hintKey);
        Visual.RollOn += HandleRollOn;
        Visual.RollOff += HandleRollOff;
    }

    public HoverHint Hint { get; }

    private void HandleRollOn(object? sender, EventArgs e)
    {
        Hint.IsVisible = true;
    }

    private void HandleRollOff(object? sender, EventArgs e)
    {
        Hint.IsVisible = false;
    }
}
