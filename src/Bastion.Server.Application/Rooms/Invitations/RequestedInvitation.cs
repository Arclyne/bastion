using System;

namespace Bastion.Server.Application.Rooms.Invitations;

public sealed record RequestedInvitation
{
    public RequestedInvitation(string friendCode, RequestedRoomSettings requestedSettings)
    {
        ArgumentNullException.ThrowIfNull(friendCode);
        ArgumentNullException.ThrowIfNull(requestedSettings);

        FriendCode = friendCode;
        RequestedSettings = requestedSettings;
    }

    public string FriendCode { get; }

    public RequestedRoomSettings RequestedSettings { get; }
}
