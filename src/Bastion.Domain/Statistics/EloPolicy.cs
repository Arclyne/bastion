using System;
using System.Collections.Generic;
using Bastion.Domain.Matches;

namespace Bastion.Domain.Statistics;

public static class EloPolicy
{
    public const int KFactor = 32;

    private const double RatingScale = 400;
    private const double ExponentBase = 10;
    private const double WinScore = 1;
    private const double DrawScore = 0.5;
    private const double LossScore = 0;

    public static short CalculateFinalElo(short ownElo, short rivalElo, ParticipationResult result)
    {
        var duel = new EloDuel(rivalElo, result);
        return CalculateFinalElo(ownElo, [duel]);
    }

    public static short CalculateFinalElo(short ownElo, IReadOnlyCollection<EloDuel> duels)
    {
        ArgumentNullException.ThrowIfNull(duels);
        if (duels.Count == 0)
        {
            throw new ArgumentException("At least one duel is needed to rate a player.", nameof(duels));
        }

        double duelFactor = (double)KFactor / duels.Count;
        double eloChange = 0;
        foreach (EloDuel duel in duels)
        {
            double expectedScore = CalculateExpectedScore(ownElo, duel.RivalElo);
            double actualScore = ToScore(duel.Result);
            eloChange += duelFactor * (actualScore - expectedScore);
        }

        double roundedChange = Math.Round(eloChange, MidpointRounding.AwayFromZero);
        int wholeChange = (int)roundedChange;
        int finalEloNumber = ownElo + wholeChange;
        short finalElo = (short)finalEloNumber;
        return finalElo;
    }

    private static double CalculateExpectedScore(short ownElo, short rivalElo)
    {
        double ratingGap = (rivalElo - ownElo) / RatingScale;
        double rivalAdvantage = Math.Pow(ExponentBase, ratingGap);
        double expectedScore = WinScore / (WinScore + rivalAdvantage);
        return expectedScore;
    }

    private static double ToScore(ParticipationResult result)
    {
        switch (result)
        {
            case ParticipationResult.Won:
                return WinScore;
            case ParticipationResult.Draw:
                return DrawScore;
            case ParticipationResult.Lost:
                return LossScore;
            default:
                throw new ArgumentOutOfRangeException(nameof(result), result, "The result has no elo score.");
        }
    }
}
