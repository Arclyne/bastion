using System;
using Bastion.Client.Controls;
using Bastion.Client.Screens;
using Gum.Wireframe;

namespace Bastion.Client.Platform;

public sealed class ScreenHost : IScreenHost
{
    private readonly InteractiveGue _root;
    private readonly InteractiveGue _modalRoot;
    private KeyboardHold _keyboardHold = new();
    private ScreenView? _shownScreen;

    public ScreenHost(InteractiveGue root, InteractiveGue modalRoot)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(modalRoot);

        _root = root;
        _modalRoot = modalRoot;
    }

    public void ShowScreen(ScreenView screen)
    {
        ArgumentNullException.ThrowIfNull(screen);

        RemoveShownScreen();
        _shownScreen = screen;
        foreach (ModalLayer dialogModalLayer in screen.Dialogs)
        {
            dialogModalLayer.IsOpenChanged += HandleDialogIsOpenChanged;
            if (dialogModalLayer.IsOpen)
            {
                PlaceDialog(dialogModalLayer);
            }
        }

        _root.AddChild(screen);
        if (screen is IFocusableScreen focusableScreen)
        {
            focusableScreen.FocusFirstField();
        }
    }

    private void RemoveShownScreen()
    {
        if (_shownScreen is null)
        {
            return;
        }

        foreach (ModalLayer dialogModalLayer in _shownScreen.Dialogs)
        {
            dialogModalLayer.IsOpenChanged -= HandleDialogIsOpenChanged;
        }

        _root.Children.Remove(_shownScreen.Visual);
        _modalRoot.Children.Clear();
        InteractiveGue.CurrentInputReceiver = null;
        _keyboardHold = new KeyboardHold();
    }

    private void HandleDialogIsOpenChanged(object? sender, EventArgs e)
    {
        if (sender is not ModalLayer dialogModalLayer)
        {
            return;
        }

        if (dialogModalLayer.IsOpen)
        {
            PlaceDialog(dialogModalLayer);
            return;
        }

        RemoveDialog(dialogModalLayer);
    }

    private void PlaceDialog(ModalLayer dialogModalLayer)
    {
        dialogModalLayer.Visual.RefreshLocalization();
        _modalRoot.AddChild(dialogModalLayer);
        if (dialogModalLayer.ShouldHoldKeyboard)
        {
            _keyboardHold.Take();
        }
    }

    private void RemoveDialog(ModalLayer dialogModalLayer)
    {
        _modalRoot.Children.Remove(dialogModalLayer.Visual);
        if (dialogModalLayer.ShouldHoldKeyboard)
        {
            _keyboardHold.GiveBack();
            return;
        }

        _keyboardHold.ForgetField();
    }
}
