using Gum.Wireframe;

namespace Bastion.Client.Controls;

public sealed class KeyboardHold
{
    private IInputReceiver? _interruptedReceiver;
    private int _holderCount;

    public void Take()
    {
        _interruptedReceiver = InteractiveGue.CurrentInputReceiver ?? _interruptedReceiver;
        InteractiveGue.CurrentInputReceiver = null;
        _holderCount++;
    }

    public void GiveBack()
    {
        _holderCount--;
        if (_holderCount > 0)
        {
            return;
        }

        InteractiveGue.CurrentInputReceiver ??= _interruptedReceiver;
        ForgetField();
    }

    public void ForgetField()
    {
        _interruptedReceiver = null;
    }
}
