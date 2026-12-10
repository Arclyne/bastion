using System;
using Bastion.Client.Networking.Profiles;

namespace Bastion.Client.Networking.Matchmaking;

public sealed record FoundMatchParticipant
{
    public FoundMatchParticipant(string nickname, short? eloRating, byte turnOrder)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        Nickname = nickname;
        EloRating = eloRating;
        TurnOrder = turnOrder;
    }

    public string Nickname { get; }

    public short? EloRating { get; }

    public byte TurnOrder { get; }

    public PlayerAvatar Avatar { get; init; } = PlayerAvatar.Unknown;
}
