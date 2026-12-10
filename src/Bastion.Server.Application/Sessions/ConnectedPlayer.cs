using System;
using Bastion.Domain.Profiles;

namespace Bastion.Server.Application.Sessions;

public sealed record ConnectedPlayer
{
    public ConnectedPlayer(int accountId, string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        AccountId = accountId;
        Nickname = nickname;
    }

    public int AccountId { get; }

    public string Nickname { get; }

    public ProfileAvatar Avatar { get; init; } = ProfileAvatar.Default;
}
