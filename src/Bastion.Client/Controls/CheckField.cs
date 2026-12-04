using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;

namespace Bastion.Client.Controls;

public sealed class CheckField : CheckBox
{
    private const float RowHeight = 48;

    private readonly CheckBoxSkin _skin;

    public CheckField(float width)
    {
        Width = width;
        WidthUnits = DimensionUnitType.Absolute;
        Height = RowHeight;
        HeightUnits = DimensionUnitType.Absolute;
        _skin = CheckBoxSkin.CreateAndAttach(this);
    }

    public bool HasError
    {
        get => _skin.HasError;
        set => _skin.HasError = value;
    }
}
