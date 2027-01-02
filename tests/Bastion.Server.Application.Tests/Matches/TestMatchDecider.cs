using System;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Matches.Moves;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Tests.GameModes;
using Xunit;

namespace Bastion.Server.Application.Tests.Matches;

public sealed class TestMatchDecider
{
    private const int FirstAccountId = 12;
    private const int SecondAccountId = 13;
    private const int ThirdAccountId = 14;
    private const int FourthAccountId = 15;
    private const short StartingElo = 1000;
    private const byte ClockMinutes = 5;
    private const char MoveSeparator = ' ';
    private const string FirstReachesTheGoal = "e2 e8 e3 e7 e4 e6 e5 d6 e6 c6 e7 b6 e8 a6 e9";

    private static readonly DateTime _startedAt = new(2027, 1, 1, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _firstEventAt = new(2027, 1, 1, 18, 1, 0, DateTimeKind.Utc);
    private static readonly DateTime _secondEventAt = new(2027, 1, 1, 18, 2, 0, DateTimeKind.Utc);
    private static readonly DateTime _thirdEventAt = new(2027, 1, 1, 18, 3, 0, DateTimeKind.Utc);
    private static readonly DateTime _afterClockRanOut = new(2027, 1, 1, 18, 6, 0, DateTimeKind.Utc);

    [Fact]
    public void FindAccountId_AgreedDraw_ReturnsAPlayerOfTheMatch()
    {
        Match match = StartDuel();
        match.OfferDraw(SecondAccountId, _firstEventAt);
        match.AcceptDraw(FirstAccountId, _secondEventAt);

        int accountId = MatchDecider.FindAccountId(match);

        Assert.Equal(FirstAccountId, accountId);
    }

    [Fact]
    public void FindAccountId_DuelWonAtTheGoal_ReturnsTheWinner()
    {
        Match match = StartDuel();
        PlayPawnMoves(match, FirstReachesTheGoal);

        int accountId = MatchDecider.FindAccountId(match);

        Assert.Equal(FirstAccountId, accountId);
    }

    [Fact]
    public void FindAccountId_DuelTimeout_ReturnsThePlayerWithoutTime()
    {
        Match match = StartDuel();
        match.ExpireClock(_afterClockRanOut);

        int accountId = MatchDecider.FindAccountId(match);

        Assert.Equal(FirstAccountId, accountId);
    }

    [Fact]
    public void FindAccountId_DuelAbandoned_ReturnsWhoLeft()
    {
        Match match = StartDuel();
        match.Abandon(SecondAccountId, _firstEventAt);

        int accountId = MatchDecider.FindAccountId(match);

        Assert.Equal(SecondAccountId, accountId);
    }

    [Fact]
    public void FindAccountId_DuelDrawnByDisconnection_ReturnsTheAbsentPlayer()
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        Match match = StartDuel();
        match.Disconnect(SecondAccountId, _firstEventAt);
        match.ResolveAbsence(_firstEventAt + MatchConnectionPolicy.ReturnDelay, classicMode.BoardSize);

        int accountId = MatchDecider.FindAccountId(match);

        Assert.Equal(SecondAccountId, accountId);
    }

    [Fact]
    public void FindAccountId_ThreePlayersAbandonedInTurn_ReturnsTheLastToLeave()
    {
        Match match = StartFourPlayerMatch();
        match.Abandon(FourthAccountId, _firstEventAt);
        match.Abandon(SecondAccountId, _secondEventAt);
        match.Abandon(ThirdAccountId, _thirdEventAt);

        int accountId = MatchDecider.FindAccountId(match);

        Assert.Equal(ThirdAccountId, accountId);
    }

    [Fact]
    public void FindAccountId_MatchInProgress_ThrowsArgumentException()
    {
        Match match = StartDuel();

        Action findAccountId = () => MatchDecider.FindAccountId(match);

        Assert.Throws<ArgumentException>(findAccountId);
    }

    private static Match StartDuel()
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        return StartMatch(classicMode, FirstAccountId, SecondAccountId);
    }

    private static Match StartFourPlayerMatch()
    {
        GameMode fourPlayerMode = GameModeSampleFactory.CreateFourPlayers();
        return StartMatch(fourPlayerMode, FirstAccountId, SecondAccountId, ThirdAccountId, FourthAccountId);
    }

    private static Match StartMatch(GameMode gameMode, params int[] accountIds)
    {
        var format = new MatchFormat(gameMode, ClockMinutes);
        MatchEntrant[] entrants = Array.ConvertAll(accountIds, CreateEntrant);
        return Match.StartRanked(format, entrants, _startedAt);
    }

    private static MatchEntrant CreateEntrant(int accountId)
    {
        return new MatchEntrant(accountId, StartingElo);
    }

    private static void PlayPawnMoves(Match match, string squares)
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        foreach (string square in squares.Split(MoveSeparator))
        {
            Participation mover = match.GetTurnParticipation();
            BoardCoordinates destination = BoardLayout.FindSquare(square);
            var pawnMove = new PawnMove(mover.AccountId, match.GetNextMoveNumber(), destination);
            match.MovePawn(pawnMove, classicMode.BoardSize, _firstEventAt);
        }
    }
}
