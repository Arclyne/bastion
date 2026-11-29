using System;
using Gum.Forms.Data;

namespace Bastion.Client.Screens;

public sealed class InverseBooleanConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter)
    {
        bool isTrue = value is true;
        return !isTrue;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter)
    {
        throw new NotSupportedException("The inverse of a flag is only shown, never written back.");
    }
}
