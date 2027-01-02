using System;
using System.Collections.Generic;
using System.Linq;
using Gum.Forms.Controls;
using Gum.Forms.Input;

namespace Bastion.Client.Controls;

public sealed class InputChain
{
    private readonly List<TextBoxBase> _inputs;

    public InputChain(params TextBoxBase[] inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentOutOfRangeException.ThrowIfZero(inputs.Length, nameof(inputs));

        _inputs = [.. inputs];
        foreach (TextBoxBase input in _inputs)
        {
            input.KeyDown += HandleKeyDown;
            input.EditCommitted += HandleEditCommitted;
        }
    }

    public event EventHandler? Committed;

    public void FocusFirst()
    {
        _inputs[0].IsFocused = true;
    }

    public void ReleaseFocus()
    {
        TextBoxBase? focusedInput = _inputs.Find(input => input.IsFocused);
        if (focusedInput is not null)
        {
            focusedInput.IsFocused = false;
        }
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Keys.Tab && sender is TextBoxBase input)
        {
            FocusNext(input);
        }
    }

    private void FocusNext(TextBoxBase input)
    {
        int nextPosition = _inputs.IndexOf(input) + 1;
        TextBoxBase? nextInput = _inputs
            .Skip(nextPosition)
            .Concat(_inputs.Take(nextPosition))
            .FirstOrDefault(IsOnScreen);
        if (nextInput is not null)
        {
            nextInput.IsFocused = true;
        }
    }

    private static bool IsOnScreen(TextBoxBase input)
    {
        return input.Visual.AbsoluteVisible;
    }

    private void HandleEditCommitted(object? sender, EventArgs e)
    {
        Committed?.Invoke(this, EventArgs.Empty);
    }
}
