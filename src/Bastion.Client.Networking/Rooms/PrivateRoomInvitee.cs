namespace Bastion.Client.Networking.Rooms;

public sealed record PrivateRoomInvitee
{
    public required string Nickname { get; init; }
}
