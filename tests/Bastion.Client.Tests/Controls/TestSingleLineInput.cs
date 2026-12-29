using System.Collections.Generic;
using System.Collections.ObjectModel;
using Bastion.Client.Controls;
using Gum.Forms.Controls;
using Gum.Wireframe;
using NSubstitute;
using RenderingLibrary.Graphics;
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
        InteractiveGue visual = CreateInputVisual();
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

    private static InteractiveGue CreateInputVisual()
    {
        var visual = new InteractiveGue(new InvisibleRenderable());
        InteractiveGue textVisual = CreateTextVisual();
        InteractiveGue caretVisual = CreatePart("CaretInstance", new InvisibleRenderable());
        InteractiveGue selectionVisual = CreatePart("SelectionInstance", new InvisibleRenderable());
        visual.Children.Add(textVisual);
        visual.Children.Add(caretVisual);
        visual.Children.Add(selectionVisual);
        return visual;
    }

    private static InteractiveGue CreateTextVisual()
    {
        IFormsText text = Substitute.For<IFormsText, IRenderableIpso, IVisible>();
        var wrappedLines = new List<string> { string.Empty };
        text.WrappedText.Returns(wrappedLines);
        var renderable = (IRenderableIpso)text;
        var children = new ObservableCollection<IRenderableIpso>();
        renderable.Children.Returns(children);
        return CreatePart("TextInstance", renderable);
    }

    private static InteractiveGue CreatePart(string name, IRenderable renderable)
    {
        var part = new InteractiveGue(renderable)
        {
            Name = name,
        };
        return part;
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
