using System;
using Bastion.Client.Controls;
using Bastion.Client.Tests.Fakes;
using Gum.Forms.Controls;
using Gum.Forms.Input;
using Gum.Wireframe;
using NSubstitute;
using Xunit;

namespace Bastion.Client.Tests.Controls;

public sealed class TestInputChain
{
    private const int OneCommit = 1;
    private const int NoCommits = 0;

    private readonly KeyProbe _firstInput;
    private readonly KeyProbe _lastInput;
    private readonly InputChain _inputChain;
    private int _commitCount;

    public TestInputChain()
    {
        _firstInput = CreateInput();
        _lastInput = CreateInput();
        _inputChain = new InputChain(_firstInput, _lastInput);
        _inputChain.Committed += CountCommit;
    }

    [Fact]
    public void Constructor_NoInputs_ThrowsArgumentOutOfRangeException()
    {
        Func<InputChain> createEmptyChain = () => new InputChain();

        Assert.Throws<ArgumentOutOfRangeException>(createEmptyChain);
    }

    [Fact]
    public void FocusFirst_TwoInputs_FocusesTheFirst()
    {
        _inputChain.FocusFirst();

        Assert.True(_firstInput.IsFocused);
    }

    [Fact]
    public void ReleaseFocus_FocusedInput_TakesTheFocusAway()
    {
        _inputChain.FocusFirst();

        _inputChain.ReleaseFocus();

        Assert.False(_firstInput.IsFocused);
    }

    [Fact]
    public void ReleaseFocus_NoFocusedInput_DoesNotThrow()
    {
        Exception? exception = Record.Exception(_inputChain.ReleaseFocus);

        Assert.Null(exception);
    }

    [Fact]
    public void Constructor_TabOnFirstInput_FocusesTheNext()
    {
        _firstInput.Press(Keys.Tab);

        Assert.True(_lastInput.IsFocused);
    }

    [Fact]
    public void Constructor_TabOnLastInput_ReturnsToTheFirst()
    {
        _lastInput.Press(Keys.Tab);

        Assert.True(_firstInput.IsFocused);
    }

    [Fact]
    public void Constructor_TabBeforeHiddenInput_SkipsIt()
    {
        KeyProbe shownInput = CreateInput();
        KeyProbe hiddenInput = CreateInput();
        hiddenInput.IsVisible = false;
        KeyProbe nextShownInput = CreateInput();
        _ = new InputChain(shownInput, hiddenInput, nextShownInput);

        shownInput.Press(Keys.Tab);

        Assert.True(nextShownInput.IsFocused);
    }

    [Fact]
    public void Constructor_TabOnFirstInput_DoesNotCommit()
    {
        _firstInput.Press(Keys.Tab);

        Assert.Equal(NoCommits, _commitCount);
    }

    [Fact]
    public void Constructor_EnterOnAnyInput_Commits()
    {
        _lastInput.Press(Keys.Enter);

        Assert.Equal(OneCommit, _commitCount);
    }

    private void CountCommit(object? sender, EventArgs e)
    {
        _commitCount++;
    }

    private static KeyProbe CreateInput()
    {
        InteractiveGue visual = InputVisualFactory.Create();
        return new KeyProbe(visual);
    }

    private sealed class KeyProbe : TextBox
    {
        public KeyProbe(InteractiveGue visual)
            : base(visual)
        {
        }

        public void Press(Keys key)
        {
            IInputReceiverKeyboard keyboard = Substitute.For<IInputReceiverKeyboard>();
            Keys[] typedKeys = [key];
            keyboard.KeysTyped.Returns(typedKeys);
            keyboard.GetStringTyped().Returns(string.Empty);
            IsFocused = true;
            DoKeyboardAction(keyboard);
        }
    }
}
