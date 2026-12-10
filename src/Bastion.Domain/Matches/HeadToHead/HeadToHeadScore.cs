using System;
using System.Collections.Generic;
using System.Linq;

namespace Bastion.Domain.Matches.HeadToHead;

public sealed record HeadToHeadScore
{
    public HeadToHeadScore(int firstPlayerWins, int secondPlayerWins, int draws)
    {
        FirstPlayerWins = firstPlayerWins;
        SecondPlayerWins = secondPlayerWins;
        Draws = draws;
    }

    public int FirstPlayerWins { get; }

    public int SecondPlayerWins { get; }

    public int Draws { get; }

    public static HeadToHeadScore Tally(IEnumerable<HeadToHeadOutcome> outcomes)
    {
        ArgumentNullException.ThrowIfNull(outcomes);

        List<HeadToHeadOutcome> countedOutcomes = [.. outcomes];
        int firstPlayerWins = countedOutcomes.Count(outcome => outcome == HeadToHeadOutcome.FirstPlayerWon);
        int secondPlayerWins = countedOutcomes.Count(outcome => outcome == HeadToHeadOutcome.SecondPlayerWon);
        int draws = countedOutcomes.Count(outcome => outcome == HeadToHeadOutcome.Draw);
        return new HeadToHeadScore(firstPlayerWins, secondPlayerWins, draws);
    }
}
