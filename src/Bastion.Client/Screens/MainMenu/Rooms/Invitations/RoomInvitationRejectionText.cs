using System;
using System.Collections.Generic;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Rooms;

namespace Bastion.Client.Screens.MainMenu.Rooms.Invitations;

public static class RoomInvitationRejectionText
{
    private static readonly IReadOnlyDictionary<InvitationRejection, Func<string>> _textsByRejection =
        new Dictionary<InvitationRejection, Func<string>>
        {
            [InvitationRejection.GuestAccount] = () => Strings.RoomChallengeGuest,
            [InvitationRejection.NotFriends] = () => Strings.RoomChallengeNotFriends,
            [InvitationRejection.FriendOffline] = () => Strings.RoomChallengeFriendUnavailable,
            [InvitationRejection.FriendInMatch] = () => Strings.RoomChallengeFriendUnavailable,
            [InvitationRejection.FriendSearchingMatch] = () => Strings.RoomChallengeFriendUnavailable,
            [InvitationRejection.FriendInRoom] = () => Strings.RoomChallengeFriendUnavailable,
            [InvitationRejection.NoLongerValid] = () => Strings.RoomChallengeNoLongerValid,
        };

    public static string Describe(InvitationRejection rejection, TimeSpan remainingTime)
    {
        if (rejection == InvitationRejection.AlreadyInvited)
        {
            int remainingSeconds = CountWholeSeconds(remainingTime);
            return string.Format(CultureInfo.CurrentCulture, Strings.RoomChallengeAlreadySentFormat, remainingSeconds);
        }

        bool isKnownRejection = _textsByRejection.TryGetValue(rejection, out Func<string>? readText);
        return isKnownRejection && readText is not null ? readText() : Strings.RoomRequestFailed;
    }

    public static int CountWholeSeconds(TimeSpan time)
    {
        double seconds = Math.Ceiling(time.TotalSeconds);
        return seconds > 0 ? (int)seconds : 0;
    }
}
