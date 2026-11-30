using System;

namespace Bastion.Client.Networking.Profiles;

public sealed record ProfileOwner
{
    public ProfileOwner(string nickname, byte iconId, bool isGuest)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        Nickname = nickname;
        IconId = iconId;
        IsGuest = isGuest;
    }

    public string Nickname { get; }

    public byte IconId { get; }

    public bool IsGuest { get; }

    public string PhotoId { get; init; } = string.Empty;

    public string FriendCode { get; init; } = string.Empty;

    public bool HasPhoto => PhotoId.Length > 0;
}
