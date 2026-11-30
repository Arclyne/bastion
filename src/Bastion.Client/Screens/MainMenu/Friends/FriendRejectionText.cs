using System;
using System.Collections.Generic;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Friends;

namespace Bastion.Client.Screens.MainMenu.Friends;

public static class FriendRejectionText
{
    private static readonly IReadOnlyDictionary<FriendshipRejection, Func<string>> _textsByRejection =
        new Dictionary<FriendshipRejection, Func<string>>
        {
            [FriendshipRejection.PlayerNotFound] = () => Strings.FriendsRejectedNotFound,
            [FriendshipRejection.OwnAccount] = () => Strings.FriendsItsYou,
            [FriendshipRejection.AlreadyFriends] = () => Strings.FriendsAlreadyFriend,
            [FriendshipRejection.RequestAlreadySent] = () => Strings.FriendsRejectedAlreadySent,
            [FriendshipRejection.FriendLimitReached] = () => Strings.FriendsRejectedOwnLimit,
            [FriendshipRejection.RecipientFriendLimitReached] = () => Strings.FriendsRejectedTheirLimit,
            [FriendshipRejection.RequestNotFound] = () => Strings.FriendsRejectedRequestNotFound,
            [FriendshipRejection.NotFriends] = () => Strings.FriendsRejectedNotFriends,
            [FriendshipRejection.GuestAccount] = () => Strings.RegisteredAccountsOnly,
        };

    public static string Describe(FriendshipRejection rejection)
    {
        Func<string>? readText = _textsByRejection.GetValueOrDefault(rejection);
        if (readText is null)
        {
            throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported friendship rejection.");
        }

        return readText();
    }
}
