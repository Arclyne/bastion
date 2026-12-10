using System;
using Bastion.Client.Networking.Rooms;

namespace Bastion.Client.Networking.Notifications.Rooms;

public sealed class RoomInvitationEndedEventArgs : EventArgs
{
    public RoomInvitationEndedEventArgs(string hostNickname, string inviteeNickname, InvitationEndReason reason)
    {
        ArgumentNullException.ThrowIfNull(hostNickname);
        ArgumentNullException.ThrowIfNull(inviteeNickname);

        HostNickname = hostNickname;
        InviteeNickname = inviteeNickname;
        Reason = reason;
    }

    public string HostNickname { get; }

    public string InviteeNickname { get; }

    public InvitationEndReason Reason { get; }
}
