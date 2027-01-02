using System;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Matches.Moves;
using Bastion.Domain.Matches.Walls;
using Bastion.Server.Application.Tests.GameModes;

namespace Bastion.Server.Application.Tests.Matches;

public static class BlockedPawnMatchFactory
{
    public const int FirstAccountId = 31;
    public const int SecondAccountId = 32;
    public const int ThirdAccountId = 33;
    public const int FourthAccountId = 34;
    public const byte SingleWall = 1;
    public const byte TwoWalls = 2;
    public const string LastPawnMove = "g5";
    public const string LastWall = "e1|";
    public const string LastStepToTheGoal = "a5";
    private const byte BoardSize = 9;
    private const byte ClockMinutes = 5;
    private const char VerticalMark = '|';
    private const char HorizontalMark = '-';
    private const char PlaySeparator = ' ';
    private const int SecondsPerPlay = 1;

    private const string WallFirstPlays =
        "d1| e8 a8- e1| e2 e7 b5 h5 e1 e6 c5 g5 e2 e5 d5 h5 e1 e4 d4 g5 e2 e3 d3 h5 e1 e2 e3";

    private const string WallLastPlays =
        "d1| e8 a8- h5 e2 e7 b5 g5 e1 e6 c5 h5 e2 e5 d5 g5 e1 e4 d4 h5 e2 e3 d3 g5 e1 e2 e3";

    private const string GoalLastPlays =
        "d1| e8 a8- e1| e2 e7 b5 h5 e1 e6 b4 g5 e2 e5 b3 f5 e1 e4 c3 e5 e2 e3 d3 d5 e1 e4 d4 c5 e2 e3 d3 b5 e1 e2 e3";

    public static DateTime StartedAt { get; } = new(2026, 11, 20, 18, 0, 0, DateTimeKind.Utc);

    public static DateTime PlayedAt { get; } = new(2026, 11, 20, 18, 1, 0, DateTimeKind.Utc);

    public static Match CreateBeforeLastPawnMove(byte wallsPerPlayer)
    {
        return Create(wallsPerPlayer, WallFirstPlays);
    }

    public static Match CreateBeforeLastWall()
    {
        return Create(SingleWall, WallLastPlays);
    }

    public static Match CreateBeforeTheFirstPlay()
    {
        return Create(SingleWall, plays: string.Empty);
    }

    public static Match CreateBeforeReachingTheGoal()
    {
        return Create(SingleWall, GoalLastPlays);
    }

    public static void Play(Match match, string play, DateTime playedAt)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(play);

        int accountId = match.GetTurnParticipation().AccountId;
        short moveNumber = match.GetNextMoveNumber();
        string squareName = play.TrimEnd(VerticalMark, HorizontalMark);
        BoardCoordinates square = BoardLayout.ParseSquare(squareName);
        if (squareName == play)
        {
            var pawnMove = new PawnMove(accountId, moveNumber, square);
            match.MovePawn(pawnMove, BoardSize, playedAt);
            return;
        }

        WallOrientation orientation = play.EndsWith(VerticalMark)
            ? WallOrientation.Vertical
            : WallOrientation.Horizontal;
        var wall = new Wall(square, orientation);
        var placement = new WallPlacement(accountId, moveNumber, wall);
        match.PlaceWall(placement, BoardSize, playedAt);
    }

    private static Match Create(byte wallsPerPlayer, string plays)
    {
        GameMode fourPlayerMode = GameModeSampleFactory.CreateFourPlayers();
        var format = new MatchFormat(fourPlayerMode, ClockMinutes) { WallsPerPlayer = wallsPerPlayer };
        MatchEntrant[] entrants =
        [
            new(FirstAccountId, EloRating: null),
            new(SecondAccountId, EloRating: null),
            new(ThirdAccountId, EloRating: null),
            new(FourthAccountId, EloRating: null),
        ];
        var match = Match.StartPrivate(format, entrants, StartedAt);
        string[] playedMoves = plays.Split(PlaySeparator, StringSplitOptions.RemoveEmptyEntries);
        DateTime playedAt = StartedAt;
        foreach (string play in playedMoves)
        {
            playedAt = playedAt.AddSeconds(SecondsPerPlay);
            Play(match, play, playedAt);
        }

        return match;
    }
}
