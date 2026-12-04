using System;
using Bastion.Client.Networking.Matches;
using Bastion.Domain.Matches;

namespace Bastion.Client.Screens.Matches;

public static class MatchWallTranslator
{
    public static WallOrientation ToWallOrientation(PlacedWallOrientation orientation)
    {
        return orientation switch
        {
            PlacedWallOrientation.Horizontal => WallOrientation.Horizontal,
            PlacedWallOrientation.Vertical => WallOrientation.Vertical,
            _ => throw new ArgumentOutOfRangeException(
                                nameof(orientation),
                                orientation,
                                "Unsupported wall orientation."),
        };
    }

    public static PlacedWallOrientation ToPlacedWallOrientation(WallOrientation orientation)
    {
        return orientation switch
        {
            WallOrientation.Horizontal => PlacedWallOrientation.Horizontal,
            WallOrientation.Vertical => PlacedWallOrientation.Vertical,
            _ => throw new ArgumentOutOfRangeException(
                                nameof(orientation),
                                orientation,
                                "Unsupported wall orientation."),
        };
    }

    public static WallRejectionReason ToRejectionReason(WallPlacementRejection rejection)
    {
        return rejection switch
        {
            WallPlacementRejection.NoWallsLeft => WallRejectionReason.NoWallsLeft,
            WallPlacementRejection.OutOfBoard => WallRejectionReason.OutOfBoard,
            WallPlacementRejection.GrooveTaken => WallRejectionReason.GrooveTaken,
            WallPlacementRejection.WouldBlockPlayer => WallRejectionReason.WouldBlockPlayer,
            _ => throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported wall rejection."),
        };
    }
}
