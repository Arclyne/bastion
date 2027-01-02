using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Matches;

namespace Bastion.Server.Application.Matches.Closure;

public static class MatchDecider
{
    public static int FindAccountId(Match finishedMatch)
    {
        ArgumentNullException.ThrowIfNull(finishedMatch);

        Participation deciding = finishedMatch.EndReason switch
        {
            MatchEndReason.Goal => FindLastArrival(finishedMatch),
            MatchEndReason.Draw => finishedMatch.Participations.First(),
            MatchEndReason.Timeout or MatchEndReason.Resignation or MatchEndReason.Abandonment
                or MatchEndReason.Disconnection => FindLastDeparture(finishedMatch),
            null => throw new ArgumentException("A match in progress has no deciding player.", nameof(finishedMatch)),
            _ => throw new ArgumentOutOfRangeException(
                nameof(finishedMatch),
                finishedMatch.EndReason,
                "Unsupported end reason."),
        };
        return deciding.AccountId;
    }

    private static Participation FindLastArrival(Match finishedMatch)
    {
        Participation lastArrival = finishedMatch.Participations
            .Where(HasArrived)
            .OrderBy(participation => participation.Placement)
            .Last();
        return lastArrival;
    }

    private static bool HasArrived(Participation participation)
    {
        return participation.EndReason == MatchEndReason.Goal || participation.Result == ParticipationResult.Won;
    }

    private static Participation FindLastDeparture(Match finishedMatch)
    {
        IEnumerable<Participation> departures = finishedMatch.Participations
            .Where(participation => participation.EndReason == finishedMatch.EndReason)
            .OrderBy(participation => participation.Placement);
        Participation? lastDeparture = departures.FirstOrDefault();
        Participation deciding = lastDeparture ?? FindLoser(finishedMatch);
        return deciding;
    }

    private static Participation FindLoser(Match finishedMatch)
    {
        return finishedMatch.Participations.First(participation => participation.Result == ParticipationResult.Lost);
    }
}
