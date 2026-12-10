using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Walls;
using Bastion.Domain.Matchmaking;
using Bastion.Server.Adapters.Persistence.Tests;
using Bastion.Server.Application.Matches.Abandonment;
using Bastion.Server.Application.Matches.Clock;
using Bastion.Server.Application.Matches.Moves;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Application.Matchmaking.Search;
using Bastion.Server.Application.Rooms;
using Xunit;

namespace Bastion.Server.Integration.Tests.Matches;

public sealed class TestMatchFlow : IDisposable
{
    private const byte LongClockMinutes = 10;
    private const byte ShortClockMinutes = 3;
    private const byte FourPlayerWalls = 5;
    private const short EvenDuelWinnerElo = 1016;
    private const short EvenDuelLoserElo = 984;
    private const string FarCornerGroove = "a7";
    private const int RoundsToFirstGoal = 8;
    private const int FirstPlace = 1;
    private const int SecondPlace = 2;
    private const int ThirdPlace = 3;
    private const int FourthPlace = 4;

    private static readonly DateTime _signedInAt = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan _secondsPerMove = TimeSpan.FromSeconds(1);
    private static readonly SearchChoice _classicLongClock = new(GameModeCode.Classic, LongClockMinutes);
    private static readonly SearchChoice _classicShortClock = new(GameModeCode.Classic, ShortClockMinutes);

    private static readonly string[] _firstPlayerRun = ["e2", "e3", "e4", "e5", "e6", "e7", "e8", "e9"];
    private static readonly string[] _secondPlayerDetour = ["f9", "f8", "f7", "f6", "f5", "f4"];
    private static readonly string[] _thirdPlayerRun = ["a4", "b4", "c4", "d4", "e4", "f4", "g4", "h4", "i4"];
    private static readonly string[] _fourthPlayerShuffle = ["h5", "i5", "h5", "i5", "h5", "i5", "h5", "i5"];

    private readonly MatchFlowServer _server;
    private DateTime _now = _signedInAt;

    public TestMatchFlow(BastionDatabase database)
    {
        _server = new MatchFlowServer(database);
    }

    [Fact]
    public void RankedMatch_FirstPlayerReachesGoal_SavesTheEloOfBothPlayers()
    {
        IReadOnlyList<SignedInPlayer> players = StartRankedMatch(_classicLongClock, out int matchId);
        MovePawn(players[0], matchId, _firstPlayerRun[0]);
        PlaceWall(players[1], matchId, FarCornerGroove);
        for (int index = 0; index < _secondPlayerDetour.Length; index++)
        {
            MovePawn(players[0], matchId, _firstPlayerRun[index + 1]);
            MovePawn(players[1], matchId, _secondPlayerDetour[index]);
        }

        MovePawn(players[0], matchId, _firstPlayerRun[^1]);

        (short, short) finalElos = (
            _server.FindElo(players[0], GameModeCode.Classic),
            _server.FindElo(players[1], GameModeCode.Classic));
        Assert.Equal((EvenDuelWinnerElo, EvenDuelLoserElo), finalElos);
    }

    [Fact]
    public void PrivateMatch_SecondPlayerLeavesAndTwoReachGoal_GivesTheFourPlaces()
    {
        IReadOnlyList<SignedInPlayer> players = StartPrivateFourPlayerMatch(out int matchId);
        _server.Use<IMatchAbandonmentService>(service => service.AbandonMatch(players[1].SessionToken, matchId, _now));
        for (int round = 0; round < RoundsToFirstGoal; round++)
        {
            MovePawn(players[0], matchId, _firstPlayerRun[round]);
            MovePawn(players[2], matchId, _thirdPlayerRun[round]);
            MovePawn(players[3], matchId, _fourthPlayerShuffle[round]);
        }

        MovePawn(players[2], matchId, _thirdPlayerRun[^1]);

        IEnumerable<int?> placementsInTurnOrder = _server.FindMatch(matchId).Participations
            .OrderBy(participation => participation.TurnOrder)
            .Select(participation => (int?)participation.Placement);
        Assert.Equal([FirstPlace, FourthPlace, SecondPlace, ThirdPlace], placementsInTurnOrder);
    }

    [Fact]
    public void RankedMatch_ClockOfFirstPlayerRunsOut_EndsTheMatchByTimeout()
    {
        StartRankedMatch(_classicShortClock, out int matchId);
        DateTime afterTheClock = _now + MatchClockPolicy.OpeningDelay + TimeSpan.FromMinutes(ShortClockMinutes) + _secondsPerMove;

        _server.Use<IMatchClockService>(service => service.ExpireRunOutClocks(afterTheClock));

        Assert.Equal(MatchEndReason.Timeout, _server.FindMatch(matchId).EndReason);
    }

    public void Dispose()
    {
        _server.Dispose();
    }

    private IReadOnlyList<SignedInPlayer> StartRankedMatch(SearchChoice choice, out int matchId)
    {
        SignedInPlayer[] players = [_server.SignInNewPlayer(_now), _server.SignInNewPlayer(_now)];
        foreach (SignedInPlayer player in players)
        {
            _server.Use<IMatchSearchService>(service => service.StartSearch(player.SessionToken, choice, _now));
        }

        _server.Use<IMatchmakingDispatcher>(dispatcher => dispatcher.ReviewAndNotify(_now));
        matchId = _server.FindUnfinishedMatchId(players[0]);
        return _server.ListInTurnOrder(matchId, players);
    }

    private IReadOnlyList<SignedInPlayer> StartPrivateFourPlayerMatch(out int matchId)
    {
        SignedInPlayer host = _server.SignInNewPlayer(_now);
        SignedInPlayer[] guests = [_server.SignInNewPlayer(_now), _server.SignInNewPlayer(_now), _server.SignInNewPlayer(_now)];
        var settings = new RequestedRoomSettings(GameModeCode.FourPlayers, FourPlayerWalls, LongClockMinutes);
        RoomSnapshot room = _server.Ask<IPrivateRoomService, RoomSnapshot>(
            service => service.CreateRoom(host.SessionToken, settings, _now));
        foreach (SignedInPlayer guest in guests)
        {
            _server.Use<IPrivateRoomService>(service => service.JoinRoom(guest.SessionToken, room.Identity.Code, _now));
            _server.Use<IPrivateRoomService>(service => service.SetReady(guest.SessionToken, true, _now));
        }

        int startedMatchId = _server.Ask<IPrivateRoomService, int>(service => service.StartMatch(host.SessionToken, _now));
        matchId = startedMatchId;
        return _server.ListInTurnOrder(startedMatchId, [host, .. guests]);
    }

    private void MovePawn(SignedInPlayer player, int matchId, string destinationSquare)
    {
        _now += _secondsPerMove;
        short moveNumber = _server.FindMatch(matchId).GetNextMoveNumber();
        var chosenMove = new ChosenPawnMove(matchId, moveNumber, destinationSquare);
        _server.Use<IMatchMoveService>(service => service.MovePawn(player.SessionToken, chosenMove, _now));
    }

    private void PlaceWall(SignedInPlayer player, int matchId, string groove)
    {
        _now += _secondsPerMove;
        var chosenWall = new ChosenWall
        {
            MatchId = matchId,
            MoveNumber = _server.FindMatch(matchId).GetNextMoveNumber(),
            Groove = groove,
            Orientation = WallOrientation.Horizontal,
        };
        _server.Use<IMatchMoveService>(service => service.PlaceWall(player.SessionToken, chosenWall, _now));
    }
}
