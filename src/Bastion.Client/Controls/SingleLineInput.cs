using System;
using Gum.Forms.Controls;

namespace Bastion.Client.Controls;

public static class SingleLineInput
{
    public static void Attach(TextBoxBase input)
    {
        ArgumentNullException.ThrowIfNull(input);

        input.PreviewTextInput += HandlePreviewTextInput;
    }

    private static void HandlePreviewTextInput(object? sender, TextCompositionEventArgs e)
    {
        string singleLineText = e.Text.ReplaceLineEndings(string.Empty);
        if (sender is not TextBoxBase input || singleLineText == e.Text)
        {
            return;
        }

        e.Handled = true;
        foreach (char character in singleLineText)
        {
            input.HandleCharEntered(character);
        }
    }
}
