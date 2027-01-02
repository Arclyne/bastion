using Bastion.Client.Networking.Profiles;

namespace Bastion.Client.Networking.Rooms;

public sealed record PrivateRoomMember
{
    public required string Nickname { get; init; }

    public required int SeatIndex { get; init; }

    public required bool IsReady { get; init; }

    public required bool IsHost { get; init; }

    public bool IsAway { get; init; }

    public PlayerAvatar Avatar { get; init; } = PlayerAvatar.Unknown;
}
