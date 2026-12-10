using Bastion.Client.Networking.Profiles;

namespace Bastion.Client.Networking.Rooms;

public sealed record PrivateRoomInvitee
{
    public required string Nickname { get; init; }

    public PlayerAvatar Avatar { get; init; } = PlayerAvatar.Unknown;
}
