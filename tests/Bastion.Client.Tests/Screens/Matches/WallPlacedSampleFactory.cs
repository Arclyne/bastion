using Bastion.Client.Networking.Matches.Moves;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Domain.Matches;

namespace Bastion.Client.Tests.Screens.Matches;

public static class WallPlacedSampleFactory
{
    public const byte WallsLeftAfterFirstWall = 9;

    public static WallPlacedEventArgs CreateFirstWall(string placerNickname, string groove)
    {
        return CreateFirstWall(JoinedMatchSampleFactory.MatchId, placerNickname, groove);
    }

    public static WallPlacedEventArgs CreateFirstWall(int matchId, string placerNickname, string groove)
    {
        return new WallPlacedEventArgs
        {
            MatchId = matchId,
            PlacerNickname = placerNickname,
            Groove = groove,
            Orientation = PlacedWallOrientation.Horizontal,
            RemainingWalls = WallsLeftAfterFirstWall,
            NextTurnOrder = Match.SecondTurnOrder,
            NextMoveNumber = PawnMovedSampleFactory.SecondMoveNumber,
            RemainingClockMilliseconds = null,
        };
    }
}
