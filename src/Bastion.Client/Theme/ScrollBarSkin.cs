using System;
using Gum.Forms.Controls;
using Gum.Forms.DefaultVisuals.V3;

namespace Bastion.Client.Theme;

public static class ScrollBarSkin
{
    public static void ApplyTo(ScrollViewer scrollViewer)
    {
        ArgumentNullException.ThrowIfNull(scrollViewer);

        var scrollViewerVisual = (ScrollViewerVisual)scrollViewer.Visual;
        var scrollBarVisual = (ScrollBarVisual)scrollViewerVisual.VerticalScrollBarInstance;
        scrollBarVisual.TrackInstance.Visible = false;
        scrollBarVisual.ScrollArrowColor = Palette.Body;
        ButtonVisual thumbVisual = scrollBarVisual.ThumbInstance;
        thumbVisual.BackgroundColor = Palette.BorderHover;
        ColorArrowButton(scrollBarVisual.UpButtonInstance);
        ColorArrowButton(scrollBarVisual.DownButtonInstance);
    }

    private static void ColorArrowButton(ButtonVisual? arrowButton)
    {
        arrowButton?.BackgroundColor = Palette.BorderStrong;
    }
}
