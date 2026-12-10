using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;

namespace Bastion.Client.Controls;

public sealed class LanguagePicker : ComboBox
{
    public LanguagePicker(float width, float height)
    {
        Width = width;
        WidthUnits = DimensionUnitType.Absolute;
        Height = height;
        HeightUnits = DimensionUnitType.Absolute;
        DisplayMemberPath = nameof(SupportedLanguage.DisplayName);
        PickerSkin.CreateAndAttach(this);
    }
}
