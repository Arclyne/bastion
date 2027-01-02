using System;
using Gum.Mvvm;

namespace Bastion.Client.Screens.MainMenu.Settings;

public sealed class LinkSlotViewModel : ViewModel
{
    public LinkSlotViewModel(int position)
    {
        Position = position;
        Text = string.Empty;
        ErrorText = string.Empty;
    }

    public int Position { get; }

    public bool IsShown
    {
        get => Get<bool>();
        set => Set(value);
    }

    public bool IsEditable
    {
        get => Get<bool>();
        set => Set(value);
    }

    public string Text
    {
        get => Get<string>();
        set
        {
            if (value is null || !Set(value))
            {
                return;
            }

            ErrorText = string.Empty;
        }
    }

    public string ErrorText
    {
        get => Get<string>();
        set => Set(value);
    }

    [DependsOn(nameof(ErrorText))]
    public bool HasError => ErrorText.Length > 0;

    public void TakeLinkFrom(LinkSlotViewModel nextSlot)
    {
        ArgumentNullException.ThrowIfNull(nextSlot);

        Text = nextSlot.Text;
        ErrorText = nextSlot.ErrorText;
    }

    public void Empty()
    {
        IsShown = false;
        Text = string.Empty;
        ErrorText = string.Empty;
    }
}
