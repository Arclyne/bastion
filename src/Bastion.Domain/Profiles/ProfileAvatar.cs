using System;

namespace Bastion.Domain.Profiles;

public sealed record ProfileAvatar
{
    public ProfileAvatar(byte iconId, string photoId)
    {
        ArgumentNullException.ThrowIfNull(photoId);

        IconId = iconId;
        PhotoId = photoId;
    }

    public static ProfileAvatar Default { get; } = new(ProfilePolicy.FirstIconId, string.Empty);

    public byte IconId { get; }

    public string PhotoId { get; }
}
