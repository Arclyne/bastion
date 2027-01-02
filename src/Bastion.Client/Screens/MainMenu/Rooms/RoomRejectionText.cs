using System;
using System.Collections.Generic;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Rooms;

namespace Bastion.Client.Screens.MainMenu.Rooms;

public static class RoomRejectionText
{
    private static readonly IReadOnlyDictionary<RoomRejection, Func<string>> _textsByRejection =
        new Dictionary<RoomRejection, Func<string>>
        {
            [RoomRejection.NotificationsUnavailable] = () => Strings.RoomNotificationsUnavailable,
            [RoomRejection.UnfinishedMatch] = () => Strings.RoomBusyMatch,
            [RoomRejection.SearchingMatch] = () => Strings.RoomBusySearching,
            [RoomRejection.InRoom] = () => Strings.RoomBusyInRoom,
            [RoomRejection.RoomFull] = () => Strings.RoomChallengeRoomFull,
            [RoomRejection.TooManyPlayers] = () => Strings.RoomTooManyPlayers,
            [RoomRejection.NotReadyToStart] = () => Strings.RoomNotReadyToStart,
            [RoomRejection.GuestAccount] = () => Strings.RegisteredAccountsOnly,
            [RoomRejection.InvalidOptions] = () => Strings.MatchSearchInvalidChoice,
        };

    private static readonly HashSet<RoomRejection> _unavailableRoomRejections =
    [
        RoomRejection.RoomNotFound,
        RoomRejection.RoomFull,
        RoomRejection.Kicked,
        RoomRejection.MatchStarted,
    ];

    public static string Describe(RoomRejection rejection)
    {
        bool isKnownRejection = _textsByRejection.TryGetValue(rejection, out Func<string>? readText);
        return isKnownRejection && readText is not null ? readText() : Strings.RoomRequestFailed;
    }

    public static string DescribeJoin(RoomRejection rejection)
    {
        return _unavailableRoomRejections.Contains(rejection) ? Strings.RoomJoinUnavailable : Describe(rejection);
    }
}
