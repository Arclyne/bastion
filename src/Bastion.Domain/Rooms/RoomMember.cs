using System;
using Bastion.Domain.Profiles;

namespace Bastion.Domain.Rooms;

public sealed class RoomMember
{
    public RoomMember(int accountId, string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        AccountId = accountId;
        Nickname = nickname;
    }

    public int AccountId { get; }

    public string Nickname { get; }

    public ProfileAvatar Avatar { get; init; } = ProfileAvatar.Default;

    public int SeatIndex { get; private set; }

    public bool IsReady { get; private set; }

    internal void TakeSeat(int seatIndex)
    {
        SeatIndex = seatIndex;
    }

    internal void SetReady(bool isReady)
    {
        IsReady = isReady;
    }
}
