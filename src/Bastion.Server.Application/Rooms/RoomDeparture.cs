using System;
using System.Collections.Generic;
using Bastion.Server.Application.Rooms.Invitations;

namespace Bastion.Server.Application.Rooms;

public sealed record RoomDeparture
{
    public RoomDeparture(int accountId, RoomSnapshot room, bool isRoomClosed)
    {
        ArgumentNullException.ThrowIfNull(room);

        AccountId = accountId;
        Room = room;
        IsRoomClosed = isRoomClosed;
    }

    public int AccountId { get; }

    public RoomSnapshot Room { get; }

    public bool IsRoomClosed { get; }

    public IReadOnlyList<EndedInvitation> WithdrawnInvitations { get; init; } = [];
}
