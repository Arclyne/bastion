using System;
using Bastion.Client.Theme;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using RenderingLibrary.Graphics;

namespace Bastion.Client.Controls;

public sealed class RevealToggle : ToggleButton
{
    private const float IconSize = 24;

    private readonly SpriteRuntime _icon;

    public RevealToggle(float size)
    {
        Text = string.Empty;
        Width = size;
        WidthUnits = DimensionUnitType.Absolute;
        Height = size;
        HeightUnits = DimensionUnitType.Absolute;
        ButtonSkin.CreateAndAttach(this, ButtonLookCatalog.Secondary);
        _icon = new SpriteRuntime
        {
            Width = IconSize,
            WidthUnits = DimensionUnitType.Absolute,
            Height = IconSize,
            HeightUnits = DimensionUnitType.Absolute,
            XOrigin = HorizontalAlignment.Center,
            XUnits = GeneralUnitType.PixelsFromMiddle,
            YOrigin = VerticalAlignment.Center,
            YUnits = GeneralUnitType.PixelsFromMiddle,
        };
        Visual.Children.Add(_icon);
        Checked += HandleCheckChanged;
        Unchecked += HandleCheckChanged;
        ShowIcon();
    }

    private void HandleCheckChanged(object? sender, EventArgs e)
    {
        ShowIcon();
    }

    private void ShowIcon()
    {
        _icon.Texture = IsChecked == true ? IconCatalog.HiddenPassword : IconCatalog.ShownPassword;
    }
}
