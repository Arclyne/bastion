using System;
using Bastion.Domain.Matches;
using Bastion.Domain.Statistics;
using Xunit;

namespace Bastion.Domain.Tests.Statistics;

public sealed class TestEloPolicy
{
    private const short EvenElo = 1500;
    private const short EvenWinnerFinalElo = 1516;
    private const short UnderdogElo = 1842;
    private const short FavoriteElo = 1886;
    private const short UnderdogWinnerFinalElo = 1860;
    private const short UnderdogLoserFinalElo = 1828;
    private const short UnderdogDrawFinalElo = 1844;
    private const short FavoriteDrawFinalElo = 1884;
    private const short FourPlayerEvenElo = 1500;
    private const short FourPlayerStrongElo = 1600;
    private const short FourPlayerWeakElo = 1400;
    private const short FourPlayerFirstFinalElo = 1516;
    private const short FourPlayerLastFinalElo = 1484;
    private const short EloThatLosesBelowZero = 10;
    private const short EloThatLosesToZero = 16;
    private const short EloThatLosesToOne = 17;
    private const short OneElo = 1;
    private const short FourPlayerMixedFinalElo = 1505;

    [Fact]
    public void CalculateFinalElo_EvenPlayersWin_AddsHalfTheFactor()
    {
        short finalElo = EloPolicy.CalculateFinalElo(EvenElo, EvenElo, ParticipationResult.Won);

        Assert.Equal(EvenWinnerFinalElo, finalElo);
    }

    [Fact]
    public void CalculateFinalElo_EvenPlayersDraw_KeepsElo()
    {
        short finalElo = EloPolicy.CalculateFinalElo(EvenElo, EvenElo, ParticipationResult.Draw);

        Assert.Equal(EvenElo, finalElo);
    }

    [Fact]
    public void CalculateFinalElo_UnderdogWins_AddsMoreThanHalfTheFactor()
    {
        short finalElo = EloPolicy.CalculateFinalElo(UnderdogElo, FavoriteElo, ParticipationResult.Won);

        Assert.Equal(UnderdogWinnerFinalElo, finalElo);
    }

    [Fact]
    public void CalculateFinalElo_UnderdogLoses_TakesLessThanHalfTheFactor()
    {
        short finalElo = EloPolicy.CalculateFinalElo(UnderdogElo, FavoriteElo, ParticipationResult.Lost);

        Assert.Equal(UnderdogLoserFinalElo, finalElo);
    }

    [Fact]
    public void CalculateFinalElo_UnderdogDraws_GainsElo()
    {
        short finalElo = EloPolicy.CalculateFinalElo(UnderdogElo, FavoriteElo, ParticipationResult.Draw);

        Assert.Equal(UnderdogDrawFinalElo, finalElo);
    }

    [Fact]
    public void CalculateFinalElo_FavoriteDraws_LosesElo()
    {
        short finalElo = EloPolicy.CalculateFinalElo(FavoriteElo, UnderdogElo, ParticipationResult.Draw);

        Assert.Equal(FavoriteDrawFinalElo, finalElo);
    }

    [Fact]
    public void CalculateFinalElo_FirstOfFourBeatsThreeRivals_AddsHalfTheFactor()
    {
        EloDuel[] duels =
        [
            new(FourPlayerStrongElo, ParticipationResult.Won),
            new(FourPlayerWeakElo, ParticipationResult.Won),
            new(FourPlayerEvenElo, ParticipationResult.Won),
        ];

        short finalElo = EloPolicy.CalculateFinalElo(FourPlayerEvenElo, duels);

        Assert.Equal(FourPlayerFirstFinalElo, finalElo);
    }

    [Fact]
    public void CalculateFinalElo_LastOfFourLosesThreeDuels_TakesHalfTheFactor()
    {
        EloDuel[] duels =
        [
            new(FourPlayerEvenElo, ParticipationResult.Lost),
            new(FourPlayerStrongElo, ParticipationResult.Lost),
            new(FourPlayerWeakElo, ParticipationResult.Lost),
        ];

        short finalElo = EloPolicy.CalculateFinalElo(FourPlayerEvenElo, duels);

        Assert.Equal(FourPlayerLastFinalElo, finalElo);
    }

    [Theory]
    [InlineData(EloThatLosesBelowZero, EloPolicy.LowestElo)]
    [InlineData(EloThatLosesToZero, EloPolicy.LowestElo)]
    [InlineData(EloThatLosesToOne, OneElo)]
    public void CalculateFinalElo_EvenLossNearZero_NeverGoesBelowZero(short ownElo, short expectedFinalElo)
    {
        short finalElo = EloPolicy.CalculateFinalElo(ownElo, ownElo, ParticipationResult.Lost);

        Assert.Equal(expectedFinalElo, finalElo);
    }

    [Fact]
    public void CalculateFinalElo_SecondOfFourWithMixedDuels_AddsOnlyTheNetGain()
    {
        EloDuel[] duels =
        [
            new(FourPlayerWeakElo, ParticipationResult.Won),
            new(FourPlayerStrongElo, ParticipationResult.Lost),
            new(FourPlayerEvenElo, ParticipationResult.Won),
        ];

        short finalElo = EloPolicy.CalculateFinalElo(FourPlayerEvenElo, duels);

        Assert.Equal(FourPlayerMixedFinalElo, finalElo);
    }

    [Fact]
    public void CalculateFinalElo_NoDuels_ThrowsArgumentException()
    {
        EloDuel[] duels = [];

        Action calculate = () => EloPolicy.CalculateFinalElo(FourPlayerEvenElo, duels);

        Assert.Throws<ArgumentException>(calculate);
    }
}
