using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Domain.Matches.Walls;

namespace Bastion.Client.Screens.Matches.Walls;

public static class WallRejectionText
{
    public static string Describe(WallRejectionReason reason, string blockedNickname)
    {
        ArgumentNullException.ThrowIfNull(blockedNickname);

        return reason switch
        {
            WallRejectionReason.NoWallsLeft => Strings.MatchWallNoWallsLeft,
            WallRejectionReason.OutOfBoard => Strings.MatchWallOutOfBoard,
            WallRejectionReason.GrooveTaken => Strings.MatchWallGrooveTaken,
            WallRejectionReason.WouldBlockPlayer => DescribeBlockedPlayer(blockedNickname),
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported wall rejection reason."),
        };
    }

    private static string DescribeBlockedPlayer(string blockedNickname)
    {
        string blockedName = PlayerNameText.Show(blockedNickname);
        return string.Format(CultureInfo.CurrentCulture, Strings.MatchWallWouldBlockFormat, blockedName);
    }
}
