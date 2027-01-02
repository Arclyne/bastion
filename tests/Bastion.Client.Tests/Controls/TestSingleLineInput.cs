using Bastion.Client.Controls;
using Bastion.Client.Tests.Fakes;
using Gum.Forms.Controls;
using Gum.Wireframe;
using Xunit;

namespace Bastion.Client.Tests.Controls;

public sealed class TestSingleLineInput
{
    private const string OneLineText = "any-password";
    private const string PastedText = OneLineText + "\r\n";
    private const string PreviousText = "previous";

    private readonly PasteProbe _input;

    public TestSingleLineInput()
    {
        InteractiveGue visual = InputVisualFactory.Create();
        _input = new PasteProbe(visual);
        SingleLineInput.Attach(_input);
    }

    [Fact]
    public void Attach_PasteWithLineBreak_InsertsOneLine()
    {
        _input.Paste(PastedText);

        Assert.Equal(OneLineText, _input.Password);
    }

    [Fact]
    public void Attach_PasteWithLineBreak_LeavesTheCaretAtTheEnd()
    {
        _input.Paste(PastedText);

        Assert.Equal(OneLineText.Length, _input.CaretIndex);
    }

    [Fact]
    public void Attach_PasteWithLineBreakOverSelection_ReplacesTheSelection()
    {
        _input.Password = PreviousText;
        _input.SelectAll();

        _input.Paste(PastedText);

        Assert.Equal(OneLineText, _input.Password);
    }

    [Fact]
    public void Attach_PasteWithLineBreak_CancelsTheOriginalPaste()
    {
        bool isCanceled = _input.Paste(PastedText);

        Assert.True(isCanceled);
    }

    [Fact]
    public void Attach_PasteWithoutLineBreak_KeepsTheOriginalPaste()
    {
        bool isCanceled = _input.Paste(OneLineText);

        Assert.False(isCanceled);
    }

    private sealed class PasteProbe : PasswordBox
    {
        public PasteProbe(InteractiveGue visual)
            : base(visual)
        {
        }

        public bool Paste(string text)
        {
            TextCompositionEventArgs composition = RaisePreviewTextInput(text);
            return composition.Handled;
        }
    }
}
