using System;

namespace Bastion.Client.Networking.Profiles;

public sealed record PlayerAvatar
{
    private const byte UnknownIconId = 0;

    public PlayerAvatar(byte iconId, string photoId)
    {
        ArgumentNullException.ThrowIfNull(photoId);

        IconId = iconId;
        PhotoId = photoId;
    }

    public static PlayerAvatar Unknown { get; } = new(UnknownIconId, string.Empty);

    public byte IconId { get; }

    public string PhotoId { get; }

    public bool HasPhoto => PhotoId.Length > 0;
}
