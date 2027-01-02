using System.Collections.Generic;
using System.Collections.ObjectModel;
using Gum.Wireframe;
using NSubstitute;
using RenderingLibrary.Graphics;

namespace Bastion.Client.Tests.Fakes;

public static class InputVisualFactory
{
    public static InteractiveGue Create()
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
}
