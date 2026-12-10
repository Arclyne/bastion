using System;

namespace Bastion.Client.Networking.Notifications.Matchmaking;

public sealed class PresenceRequestedEventArgs : EventArgs
{
    public PresenceRequestedEventArgs(TimeSpan responseWindow)
    {
        ResponseWindow = responseWindow;
    }

    public TimeSpan ResponseWindow { get; }
}
