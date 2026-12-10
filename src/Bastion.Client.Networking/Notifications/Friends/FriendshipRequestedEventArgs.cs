using System;
using Bastion.Client.Networking.Friends;

namespace Bastion.Client.Networking.Notifications.Friends;

public sealed class FriendshipRequestedEventArgs : EventArgs
{
    public FriendshipRequestedEventArgs(PendingFriendRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        Request = request;
    }

    public PendingFriendRequest Request { get; }
}
