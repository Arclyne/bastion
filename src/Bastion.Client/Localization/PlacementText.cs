using System;

namespace Bastion.Client.Localization;

public static class PlacementText
{
    private const byte FirstPlace = 1;
    private const byte SecondPlace = 2;
    private const byte ThirdPlace = 3;
    private const byte FourthPlace = 4;

    public static string Show(byte placement)
    {
        return placement switch
        {
            FirstPlace => Strings.PlacementFirst,
            SecondPlace => Strings.PlacementSecond,
            ThirdPlace => Strings.PlacementThird,
            FourthPlace => Strings.PlacementFourth,
            _ => throw new ArgumentOutOfRangeException(nameof(placement), placement, "A match has at most four places."),
        };
    }
}
