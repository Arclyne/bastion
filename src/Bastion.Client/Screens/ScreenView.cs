using System;
using System.Collections.Generic;
using Bastion.Client.Controls;
using Gum.Forms.Controls;

namespace Bastion.Client.Screens;

public abstract class ScreenView : Panel
{
    private readonly List<ModalLayer> _dialogs = [];

    protected ScreenView()
    {
        Dock(Gum.Wireframe.Dock.Fill);
    }

    public IReadOnlyList<ModalLayer> Dialogs => _dialogs;

    public virtual SceneBackdrop Backdrop => SceneBackdrop.None;

    protected static bool IsRepeatedClick()
    {
        return MainCursor.PrimaryDoubleClick;
    }

    protected bool IsOnScreen()
    {
        return Visual.Parent is not null;
    }

    protected void AddDialog(FrameworkElement content, object viewModel, string isOpenProperty)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(isOpenProperty);

        var dialogModalLayer = new ModalLayer
        {
            BindingContext = viewModel,
        };
        PlaceInDialog(dialogModalLayer, content, isOpenProperty);
    }

    protected void AddFieldlessDialog(FrameworkElement content, object viewModel, string isOpenProperty)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(isOpenProperty);

        var dialogModalLayer = new ModalLayer
        {
            BindingContext = viewModel,
            ShouldHoldKeyboard = true,
        };
        PlaceInDialog(dialogModalLayer, content, isOpenProperty);
    }

    private void PlaceInDialog(ModalLayer dialogModalLayer, FrameworkElement content, string isOpenProperty)
    {
        dialogModalLayer.SetBinding(nameof(ModalLayer.IsOpen), isOpenProperty);
        dialogModalLayer.AddChild(content);
        _dialogs.Add(dialogModalLayer);
    }
}
