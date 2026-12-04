using System;

namespace Bastion.Client.Networking.Profiles;

public sealed record PlayerAvatar
{
    public PlayerAvatar(byte iconId, string photoId)
    {
        ArgumentNullException.ThrowIfNull(photoId);

        IconId = iconId;
        PhotoId = photoId;
    }

    public byte IconId { get; }

    public string PhotoId { get; }

    public bool HasPhoto => PhotoId.Length > 0;
}
