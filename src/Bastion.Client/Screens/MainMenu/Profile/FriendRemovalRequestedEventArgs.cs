using System;
using Bastion.Client.Networking.Friends;

namespace Bastion.Client.Screens.MainMenu.Profile;

public sealed class FriendRemovalRequestedEventArgs : EventArgs
{
    public FriendRemovalRequestedEventArgs(PlayerTag friend)
    {
        ArgumentNullException.ThrowIfNull(friend);

        Friend = friend;
    }

    public PlayerTag Friend { get; }
}
