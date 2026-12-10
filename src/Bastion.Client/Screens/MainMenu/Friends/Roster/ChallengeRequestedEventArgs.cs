using System;
using Bastion.Client.Networking.Friends;

namespace Bastion.Client.Screens.MainMenu.Friends.Roster;

public sealed class ChallengeRequestedEventArgs : EventArgs
{
    public ChallengeRequestedEventArgs(PlayerTag friend)
    {
        ArgumentNullException.ThrowIfNull(friend);

        Friend = friend;
    }

    public PlayerTag Friend { get; }
}
