using System;
using Bastion.Client.Networking.Rooms;

namespace Bastion.Client.Networking.Notifications.Rooms;

public sealed class RoomInvitationReceivedEventArgs : EventArgs
{
    public RoomInvitationReceivedEventArgs(string hostNickname, PrivateRoomOptions options, TimeSpan remainingTime)
    {
        ArgumentNullException.ThrowIfNull(hostNickname);
        ArgumentNullException.ThrowIfNull(options);

        HostNickname = hostNickname;
        Options = options;
        RemainingTime = remainingTime;
    }

    public string HostNickname { get; }

    public PrivateRoomOptions Options { get; }

    public TimeSpan RemainingTime { get; }
}
