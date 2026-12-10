using System;

namespace Bastion.Domain.Matches.HeadToHead;

public static class HeadToHeadPolicy
{
    public static HeadToHeadOutcome Decide(
        HeadToHeadStanding firstPlayer,
        HeadToHeadStanding secondPlayer,
        byte playerCount)
    {
        ArgumentNullException.ThrowIfNull(firstPlayer);
        ArgumentNullException.ThrowIfNull(secondPlayer);

        if (playerCount == Match.TwoPlayerCount)
        {
            return DecideByResult(firstPlayer.Result, secondPlayer.Result);
        }

        return DecideByPlacement(firstPlayer.Placement, secondPlayer.Placement);
    }

    private static HeadToHeadOutcome DecideByResult(ParticipationResult firstResult, ParticipationResult secondResult)
    {
        if (firstResult == ParticipationResult.Won)
        {
            return HeadToHeadOutcome.FirstPlayerWon;
        }

        if (secondResult == ParticipationResult.Won)
        {
            return HeadToHeadOutcome.SecondPlayerWon;
        }

        return HeadToHeadOutcome.Draw;
    }

    private static HeadToHeadOutcome DecideByPlacement(byte? firstPlacement, byte? secondPlacement)
    {
        if (firstPlacement is null || secondPlacement is null)
        {
            throw new InvalidOperationException("Every player of a finished match of more than two has a placement.");
        }

        return firstPlacement.Value < secondPlacement.Value ? HeadToHeadOutcome.FirstPlayerWon : HeadToHeadOutcome.SecondPlayerWon;
    }
}
