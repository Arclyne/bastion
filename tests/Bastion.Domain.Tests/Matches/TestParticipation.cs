using System;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Domain.Tests.GameModes;
using Xunit;

namespace Bastion.Domain.Tests.Matches;

public sealed class TestParticipation
{
    private const byte ZeroTurnOrder = 0;
    private const byte FifthTurnOrder = 5;
    private const int FirstAccountId = 3;
    private const int SecondAccountId = 6;
    private const short StartingElo = 1000;
    private const byte ClockMinutes = 5;

    private static readonly DateTime _startedAt = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _abandonedAt = new(2026, 12, 9, 18, 1, 0, DateTimeKind.Utc);

    [Fact]
    public void GetPawnSymbol_FirstTurnOrder_ReturnsBlue()
    {
        PawnSymbol symbol = Participation.GetPawnSymbol(Match.FirstTurnOrder);

        Assert.Equal(PawnSymbol.Blue, symbol);
    }

    [Fact]
    public void GetPawnSymbol_SecondTurnOrder_ReturnsRed()
    {
        PawnSymbol symbol = Participation.GetPawnSymbol(Match.SecondTurnOrder);

        Assert.Equal(PawnSymbol.Red, symbol);
    }

    [Fact]
    public void GetPawnSymbol_ZeroTurnOrder_ThrowsArgumentOutOfRangeException()
    {
        Action getPawnSymbol = () => Participation.GetPawnSymbol(ZeroTurnOrder);

        Assert.Throws<ArgumentOutOfRangeException>(getPawnSymbol);
    }

    [Fact]
    public void GetPawnSymbol_FifthTurnOrder_ThrowsArgumentOutOfRangeException()
    {
        Action getPawnSymbol = () => Participation.GetPawnSymbol(FifthTurnOrder);

        Assert.Throws<ArgumentOutOfRangeException>(getPawnSymbol);
    }

    [Fact]
    public void HasEloChange_PrivateMatchPlayer_ReturnsFalse()
    {
        Match match = StartPrivateMatch();
        match.Abandon(FirstAccountId, _abandonedAt);
        Participation winner = match.GetParticipation(SecondAccountId);

        bool hasEloChange = winner.HasEloChange();

        Assert.False(hasEloChange);
    }

    [Fact]
    public void HasEloChange_RatedRankedPlayer_ReturnsTrue()
    {
        Match match = StartRankedMatch();
        match.Abandon(FirstAccountId, _abandonedAt);
        match.Rate();
        Participation winner = match.GetParticipation(SecondAccountId);

        bool hasEloChange = winner.HasEloChange();

        Assert.True(hasEloChange);
    }

    [Fact]
    public void HasEloChange_RankedPlayerWithoutFinalElo_ReturnsFalse()
    {
        Match match = StartRankedMatch();
        match.Abandon(FirstAccountId, _abandonedAt);
        Participation winner = match.GetParticipation(SecondAccountId);

        bool hasEloChange = winner.HasEloChange();

        Assert.False(hasEloChange);
    }

    private static Match StartRankedMatch()
    {
        MatchFormat format = CreateClassicFormat();
        MatchEntrant[] entrants =
        [
            new(FirstAccountId, StartingElo),
            new(SecondAccountId, StartingElo),
        ];
        return Match.StartRanked(format, entrants, _startedAt);
    }

    private static Match StartPrivateMatch()
    {
        MatchFormat format = CreateClassicFormat();
        MatchEntrant[] entrants =
        [
            new(FirstAccountId, EloRating: null),
            new(SecondAccountId, EloRating: null),
        ];
        return Match.StartPrivate(format, entrants, _startedAt);
    }

    private static MatchFormat CreateClassicFormat()
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        return new MatchFormat(classicMode, ClockMinutes);
    }
}
