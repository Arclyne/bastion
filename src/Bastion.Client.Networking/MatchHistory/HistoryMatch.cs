using System;

namespace Bastion.Client.Networking.MatchHistory;

public sealed record HistoryMatch
{
    public HistoryMatch(HistoryLineup lineup, HistoryOutcome outcome, MatchPeriod period)
    {
        ArgumentNullException.ThrowIfNull(lineup);
        ArgumentNullException.ThrowIfNull(outcome);
        ArgumentNullException.ThrowIfNull(period);

        Lineup = lineup;
        Outcome = outcome;
        Period = period;
    }

    public HistoryLineup Lineup { get; }

    public HistoryOutcome Outcome { get; }

    public MatchPeriod Period { get; }
}
