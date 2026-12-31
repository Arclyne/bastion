using System;
using Bastion.Client.Networking.Friends;

namespace Bastion.Client.Screens.MainMenu.Friends;

public sealed class FriendshipNoticedEventArgs : EventArgs
{
    public FriendshipNoticedEventArgs(PlayerTag player)
    {
        ArgumentNullException.ThrowIfNull(player);

        Player = player;
    }

    public PlayerTag Player { get; }
}
