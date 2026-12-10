using System;
using Bastion.Domain.Matches.HeadToHead;

namespace Bastion.Server.Application.PlayedMatches;

public sealed record SharedStandings
{
    public SharedStandings(HeadToHeadStanding firstPlayer, HeadToHeadStanding secondPlayer)
    {
        ArgumentNullException.ThrowIfNull(firstPlayer);
        ArgumentNullException.ThrowIfNull(secondPlayer);

        FirstPlayer = firstPlayer;
        SecondPlayer = secondPlayer;
    }

    public HeadToHeadStanding FirstPlayer { get; }

    public HeadToHeadStanding SecondPlayer { get; }
}
