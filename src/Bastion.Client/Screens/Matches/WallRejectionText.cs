using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Domain.Matches;

namespace Bastion.Client.Screens.Matches;

public static class WallRejectionText
{
    public static string Describe(WallRejectionReason reason, string blockedNickname)
    {
        ArgumentNullException.ThrowIfNull(blockedNickname);

        switch (reason)
        {
            case WallRejectionReason.NoWallsLeft:
                return Strings.MatchWallNoWallsLeft;
            case WallRejectionReason.OutOfBoard:
                return Strings.MatchWallOutOfBoard;
            case WallRejectionReason.GrooveTaken:
                return Strings.MatchWallGrooveTaken;
            case WallRejectionReason.WouldBlockPlayer:
                return DescribeBlockedPlayer(blockedNickname);
            case WallRejectionReason.None:
            default:
                throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported wall rejection reason.");
        }
    }

    private static string DescribeBlockedPlayer(string blockedNickname)
    {
        string blockedName = PlayerNameText.Show(blockedNickname);
        return string.Format(CultureInfo.CurrentCulture, Strings.MatchWallWouldBlockFormat, blockedName);
    }
}
