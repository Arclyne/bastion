using System;
using System.Collections.Generic;
using Bastion.Domain.Matches;
using Bastion.Server.Application.Accounts;

namespace Bastion.Server.Application.PlayedMatches;

public sealed record PlayedMatch
{
    public PlayedMatch(Match match, Participation ownParticipation, IReadOnlyList<PlayerIdentity> rivals)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(ownParticipation);
        ArgumentNullException.ThrowIfNull(rivals);

        Match = match;
        OwnParticipation = ownParticipation;
        Rivals = rivals;
    }

    public Match Match { get; }

    public Participation OwnParticipation { get; }

    public IReadOnlyList<PlayerIdentity> Rivals { get; }
}
