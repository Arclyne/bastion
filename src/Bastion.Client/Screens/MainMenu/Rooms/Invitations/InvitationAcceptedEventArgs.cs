using System;
using Bastion.Client.Networking.Rooms;

namespace Bastion.Client.Screens.MainMenu.Rooms.Invitations;

public sealed class InvitationAcceptedEventArgs : EventArgs
{
    public InvitationAcceptedEventArgs(PrivateRoom room)
    {
        ArgumentNullException.ThrowIfNull(room);

        Room = room;
    }

    public PrivateRoom Room { get; }
}
