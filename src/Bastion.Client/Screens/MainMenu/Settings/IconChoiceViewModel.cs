using System.Globalization;
using Gum.Mvvm;

namespace Bastion.Client.Screens.MainMenu.Settings;

public sealed class IconChoiceViewModel : ViewModel
{
    public IconChoiceViewModel(byte iconId)
    {
        IconId = iconId;
        NumberText = iconId.ToString(CultureInfo.CurrentCulture);
    }

    public byte IconId { get; }

    public string NumberText { get; }

    public bool IsSelected
    {
        get => Get<bool>();
        set => Set(value);
    }

    [DependsOn(nameof(IsSelected))]
    public bool IsUnselected => !IsSelected;
}
