using System;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.HeadToHead;
using Xunit;

namespace Bastion.Domain.Tests.Matches;

public sealed class TestHeadToHeadPolicy
{
    private const byte TwoPlayers = 2;
    private const byte FourPlayers = 4;
    private const byte FirstPlace = 1;
    private const byte SecondPlace = 2;
    private const byte FourthPlace = 4;
    private const int OneWin = 1;
    private const int TwoWins = 2;
    private const int OneDraw = 1;
    private const int FourMatches = 4;

    [Fact]
    public void Decide_TwoPlayersFirstWon_GivesTheMatchToTheFirst()
    {
        HeadToHeadOutcome outcome = HeadToHeadPolicy.Decide(
            new HeadToHeadStanding(ParticipationResult.Won, FirstPlace),
            new HeadToHeadStanding(ParticipationResult.Lost, SecondPlace),
            TwoPlayers);

        Assert.Equal(HeadToHeadOutcome.FirstPlayerWon, outcome);
    }

    [Fact]
    public void Decide_TwoPlayersSecondWon_GivesTheMatchToTheSecond()
    {
        HeadToHeadOutcome outcome = HeadToHeadPolicy.Decide(
            new HeadToHeadStanding(ParticipationResult.Lost, SecondPlace),
            new HeadToHeadStanding(ParticipationResult.Won, FirstPlace),
            TwoPlayers);

        Assert.Equal(HeadToHeadOutcome.SecondPlayerWon, outcome);
    }

    [Fact]
    public void Decide_TwoPlayersDraw_CountsADraw()
    {
        HeadToHeadOutcome outcome = HeadToHeadPolicy.Decide(
            new HeadToHeadStanding(ParticipationResult.Draw, null),
            new HeadToHeadStanding(ParticipationResult.Draw, null),
            TwoPlayers);

        Assert.Equal(HeadToHeadOutcome.Draw, outcome);
    }

    [Fact]
    public void Decide_FourPlayersBothLost_GivesTheMatchToTheBetterPlacement()
    {
        HeadToHeadOutcome outcome = HeadToHeadPolicy.Decide(
            new HeadToHeadStanding(ParticipationResult.Lost, FourthPlace),
            new HeadToHeadStanding(ParticipationResult.Lost, SecondPlace),
            FourPlayers);

        Assert.Equal(HeadToHeadOutcome.SecondPlayerWon, outcome);
    }

    [Fact]
    public void Decide_FourPlayersWithoutPlacement_ThrowsInvalidOperationException()
    {
        Action decide = () => HeadToHeadPolicy.Decide(
            new HeadToHeadStanding(ParticipationResult.Lost, null),
            new HeadToHeadStanding(ParticipationResult.Won, FirstPlace),
            FourPlayers);

        Assert.Throws<InvalidOperationException>(decide);
    }

    [Fact]
    public void Decide_FourPlayersBetterPlacementSecond_GivesTheMatchToTheSecond()
    {
        var worsePlaced = new HeadToHeadStanding(ParticipationResult.Lost, FourthPlace);
        var betterPlaced = new HeadToHeadStanding(ParticipationResult.Lost, SecondPlace);

        HeadToHeadOutcome outcome = HeadToHeadPolicy.Decide(worsePlaced, betterPlaced, FourPlayers);

        Assert.Equal(HeadToHeadOutcome.SecondPlayerWon, outcome);
    }

    [Fact]
    public void Tally_MixedOutcomes_CountsEachKind()
    {
        HeadToHeadOutcome[] outcomes = CreateMixedOutcomes();

        var score = HeadToHeadScore.Tally(outcomes);

        Assert.Equal(new HeadToHeadScore(OneWin, TwoWins, OneDraw), score);
    }

    [Fact]
    public void Tally_MixedOutcomes_AddsUpToTheMatchesPlayed()
    {
        HeadToHeadOutcome[] outcomes = CreateMixedOutcomes();

        var score = HeadToHeadScore.Tally(outcomes);

        Assert.Equal(FourMatches, score.FirstPlayerWins + score.SecondPlayerWins + score.Draws);
    }

    private static HeadToHeadOutcome[] CreateMixedOutcomes()
    {
        return
        [
            HeadToHeadOutcome.FirstPlayerWon,
            HeadToHeadOutcome.SecondPlayerWon,
            HeadToHeadOutcome.SecondPlayerWon,
            HeadToHeadOutcome.Draw,
        ];
    }
}
