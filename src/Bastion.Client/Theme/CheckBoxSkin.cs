using System;
using Gum.Forms.Controls;
using Gum.Forms.DefaultVisuals.V3;
using Gum.GueDeriving;
using Microsoft.Xna.Framework;

namespace Bastion.Client.Theme;

public sealed class CheckBoxSkin : InteractiveSkin
{
    private const float RowRadius = 12;
    private const float BoxSize = 26;
    private const float BoxRadius = 8;
    private const float BoxBorderWidth = 2;
    private const float RowPaddingX = 8;
    private const float TextSpacing = 12;
    private const float TextWidthReduction = RowPaddingX + BoxSize + TextSpacing + RowPaddingX;

    private readonly CheckBoxVisual _visual;
    private readonly RectangleRuntime _row;
    private readonly RectangleRuntime _halo;
    private readonly RectangleRuntime _box;
    private InteractionStates _flags;
    private bool _hasError;

    private CheckBoxSkin(CheckBox checkBox)
    {
        _visual = (CheckBoxVisual)checkBox.Visual;
        _row = ShapeFactory.CreateRounded(Color.Transparent, RowRadius);
        _halo = ShapeFactory.CreateHalo(BoxRadius);
        _box = ShapeFactory.CreateRounded(Palette.White, BoxRadius);
        _box.StrokeWidth = BoxBorderWidth;

        _visual.FocusedIndicator.Visible = false;
        _visual.CheckBoxBackground.Width = BoxSize;
        _visual.CheckBoxBackground.Height = BoxSize;
        _visual.CheckBoxBackground.X = RowPaddingX;
        ShapeFactory.InsertBehindContent(_visual.CheckBoxBackground, _halo, _box);
        ShapeFactory.InsertBehindContent(_visual, _row);
        TextStyleCatalog.CheckBoxText.ApplyTo(_visual.TextInstance);
        _visual.TextInstance.X = -RowPaddingX;
        _visual.TextInstance.Width = -TextWidthReduction;
    }

    public bool HasError
    {
        get => _hasError;
        set
        {
            if (_hasError == value)
            {
                return;
            }

            _hasError = value;
            ShowState(_flags);
        }
    }

    public static CheckBoxSkin CreateAndAttach(CheckBox checkBox)
    {
        ArgumentNullException.ThrowIfNull(checkBox);

        var skin = new CheckBoxSkin(checkBox);
        skin.Attach(checkBox);
        return skin;
    }

    public override void ShowState(InteractionStates flags)
    {
        _flags = flags;
        bool isChecked = flags.HasFlag(InteractionStates.Checked);
        bool isDisabled = flags.HasFlag(InteractionStates.Disabled);
        bool isFocused = flags.HasFlag(InteractionStates.Focused);

        _visual.CheckBoxBackground.Color = Color.Transparent;
        _row.FillColor = flags.HasFlag(InteractionStates.Hovered) && !isDisabled ? Palette.QuietHover : Color.Transparent;
        _box.FillColor = PickBoxFill(isChecked, isDisabled);
        _box.StrokeColor = PickBoxBorder(flags, isChecked);
        _halo.FillColor = _hasError ? Palette.ErrorHalo : Palette.FocusHalo;
        _halo.Visible = (_hasError || isFocused) && !isDisabled;
        _visual.InnerCheck.Visible = isChecked;
        _visual.InnerCheck.Color = Palette.White;
        _visual.TextInstance.Color = isDisabled ? Palette.Muted : TextStyleCatalog.CheckBoxText.Color;
    }

    private static Color PickBoxFill(bool isChecked, bool isDisabled)
    {
        if (isChecked)
        {
            return Palette.Accent;
        }

        return isDisabled ? Palette.Disabled : Palette.White;
    }

    private Color PickBoxBorder(InteractionStates flags, bool isChecked)
    {
        if (_hasError)
        {
            return Palette.Error;
        }

        if (flags.HasFlag(InteractionStates.Disabled))
        {
            return Palette.Border;
        }

        bool isActive = isChecked || flags.HasFlag(InteractionStates.Focused) || flags.HasFlag(InteractionStates.Hovered);
        return isActive ? Palette.Accent : Palette.BorderStrong;
    }
}
