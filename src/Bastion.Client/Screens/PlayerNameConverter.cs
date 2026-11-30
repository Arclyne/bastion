using System;
using Bastion.Client.Localization;
using Gum.Forms.Data;

namespace Bastion.Client.Screens;

public sealed class PlayerNameConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter)
    {
        if (value is not string nickname)
        {
            return string.Empty;
        }

        return PlayerNameText.Show(nickname);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter)
    {
        throw new NotSupportedException("A player name is only shown, never written back.");
    }
}
