using System;
using System.Collections.Generic;
using Bastion.Client.Networking.Notifications.Rooms;
using Bastion.Contracts.Notifications.Rooms;
using Bastion.Contracts.Rooms;
using ContractEndReason = Bastion.Contracts.Notifications.Rooms.RoomInvitationEndReason;

namespace Bastion.Client.Networking.Rooms;

public static class RoomInvitationContractTranslator
{
    private static readonly IReadOnlyDictionary<RoomInvitationRejectionReason, InvitationRejection>
        _rejectionsByReason = new Dictionary<RoomInvitationRejectionReason, InvitationRejection>
        {
            [RoomInvitationRejectionReason.GuestAccount] = InvitationRejection.GuestAccount,
            [RoomInvitationRejectionReason.NotFriends] = InvitationRejection.NotFriends,
            [RoomInvitationRejectionReason.FriendOffline] = InvitationRejection.FriendOffline,
            [RoomInvitationRejectionReason.FriendInMatch] = InvitationRejection.FriendInMatch,
            [RoomInvitationRejectionReason.FriendSearchingMatch] = InvitationRejection.FriendSearchingMatch,
            [RoomInvitationRejectionReason.FriendInRoom] = InvitationRejection.FriendInRoom,
            [RoomInvitationRejectionReason.AlreadyInvited] = InvitationRejection.AlreadyInvited,
            [RoomInvitationRejectionReason.NoLongerValid] = InvitationRejection.NoLongerValid,
        };

    private static readonly IReadOnlyDictionary<ContractEndReason, InvitationEndReason> _endReasonsByReason =
        new Dictionary<ContractEndReason, InvitationEndReason>
        {
            [ContractEndReason.Declined] = InvitationEndReason.Declined,
            [ContractEndReason.Expired] = InvitationEndReason.Expired,
            [ContractEndReason.Withdrawn] = InvitationEndReason.Withdrawn,
            [ContractEndReason.Accepted] = InvitationEndReason.Accepted,
        };

    public static FriendChallenge ToFriendChallenge(string friendCode, PrivateRoomOptions options)
    {
        ArgumentNullException.ThrowIfNull(friendCode);
        ArgumentNullException.ThrowIfNull(options);

        var contractOptions = RoomContractTranslator.ToRoomOptions(options);
        return new FriendChallenge
        {
            FriendCode = friendCode,
            Options = contractOptions,
        };
    }

    public static InvitationRejection ToRejection(RoomInvitationRejectionReason reason)
    {
        bool isKnownReason = _rejectionsByReason.TryGetValue(reason, out InvitationRejection rejection);
        if (!isKnownReason)
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported invitation rejection reason.");
        }

        return rejection;
    }

    public static RoomInvitationStartedEventArgs ToStartedEventArgs(RoomInvitationNotification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);

        string hostNickname = notification.HostNickname ?? string.Empty;
        RoomOptions options = notification.Options ?? new RoomOptions();
        var privateOptions = RoomContractTranslator.ToPrivateRoomOptions(options);
        var remainingTime = TimeSpan.FromSeconds(notification.RemainingSeconds);
        return new RoomInvitationStartedEventArgs(hostNickname, privateOptions, remainingTime);
    }

    public static RoomInvitationEndedEventArgs ToEndedEventArgs(RoomInvitationEndedNotification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);

        string hostNickname = notification.HostNickname ?? string.Empty;
        string inviteeNickname = notification.InviteeNickname ?? string.Empty;
        InvitationEndReason reason = ToEndReason(notification.Reason);
        return new RoomInvitationEndedEventArgs(hostNickname, inviteeNickname, reason);
    }

    private static InvitationEndReason ToEndReason(ContractEndReason reason)
    {
        bool isKnownReason = _endReasonsByReason.TryGetValue(reason, out InvitationEndReason endReason);
        if (!isKnownReason)
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported invitation end reason.");
        }

        return endReason;
    }
}
