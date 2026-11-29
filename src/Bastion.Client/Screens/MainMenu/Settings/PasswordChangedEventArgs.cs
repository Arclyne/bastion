using System;

namespace Bastion.Client.Screens.MainMenu.Settings;

public sealed class PasswordChangedEventArgs : EventArgs
{
    public PasswordChangedEventArgs(int closedSessionCount)
    {
        ClosedSessionCount = closedSessionCount;
    }

    public int ClosedSessionCount { get; }
}
