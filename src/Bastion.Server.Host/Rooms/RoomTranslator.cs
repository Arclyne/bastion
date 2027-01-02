using System;
using System.Collections.Generic;
using Bastion.Contracts.Notifications.Rooms;
using Bastion.Contracts.Rooms;
using Bastion.Domain.Common;
using Bastion.Domain.GameModes;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Rooms.Invitations;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Common;
using CoreWCF;
using ApplicationEndReason = Bastion.Server.Application.Rooms.Invitations.RoomInvitationEndReason;
using RoomInvitationEndReason = Bastion.Contracts.Notifications.Rooms.RoomInvitationEndReason;

namespace Bastion.Server.Host.Rooms;

public static class RoomTranslator
{
    private const double NoRemainingSeconds = 0;
    private const RoomInvitationEndReason NoEndReason = (RoomInvitationEndReason)(-1);
    private const RoomInvitationRejectionReason NoInvitationReason = (RoomInvitationRejectionReason)(-1);

    private static readonly IReadOnlyDictionary<ApplicationEndReason, RoomInvitationEndReason> _endReasonsByReason =
        new Dictionary<ApplicationEndReason, RoomInvitationEndReason>
        {
            [ApplicationEndReason.Declined] = RoomInvitationEndReason.Declined,
            [ApplicationEndReason.Expired] = RoomInvitationEndReason.Expired,
            [ApplicationEndReason.Withdrawn] = RoomInvitationEndReason.Withdrawn,
            [ApplicationEndReason.Accepted] = RoomInvitationEndReason.Accepted,
        };

    private static readonly IReadOnlyDictionary<RoomInvitationRejection, RoomInvitationRejectionReason>
        _invitationReasonsByRejection = new Dictionary<RoomInvitationRejection, RoomInvitationRejectionReason>
        {
            [RoomInvitationRejection.NotFriends] = RoomInvitationRejectionReason.NotFriends,
            [RoomInvitationRejection.FriendOffline] = RoomInvitationRejectionReason.FriendOffline,
            [RoomInvitationRejection.FriendInMatch] = RoomInvitationRejectionReason.FriendInMatch,
            [RoomInvitationRejection.FriendSearchingMatch] = RoomInvitationRejectionReason.FriendSearchingMatch,
            [RoomInvitationRejection.FriendInRoom] = RoomInvitationRejectionReason.FriendInRoom,
            [RoomInvitationRejection.AlreadyInvited] = RoomInvitationRejectionReason.AlreadyInvited,
            [RoomInvitationRejection.NoLongerValid] = RoomInvitationRejectionReason.NoLongerValid,
        };

    private static readonly IReadOnlyDictionary<RoomRejection, RoomRejectionReason> _reasonsByRejection =
        new Dictionary<RoomRejection, RoomRejectionReason>
        {
            [RoomRejection.NotificationsUnavailable] = RoomRejectionReason.NotificationsUnavailable,
            [RoomRejection.UnfinishedMatch] = RoomRejectionReason.UnfinishedMatch,
            [RoomRejection.SearchingMatch] = RoomRejectionReason.SearchingMatch,
            [RoomRejection.InRoom] = RoomRejectionReason.InRoom,
            [RoomRejection.InvalidSettings] = RoomRejectionReason.InvalidOptions,
            [RoomRejection.RoomNotFound] = RoomRejectionReason.RoomNotFound,
            [RoomRejection.RoomFull] = RoomRejectionReason.RoomFull,
            [RoomRejection.Kicked] = RoomRejectionReason.Kicked,
            [RoomRejection.TooManyAttempts] = RoomRejectionReason.TooManyAttempts,
            [RoomRejection.TooManyPlayers] = RoomRejectionReason.TooManyPlayers,
            [RoomRejection.NotInRoom] = RoomRejectionReason.NotInRoom,
            [RoomRejection.NotHost] = RoomRejectionReason.NotHost,
            [RoomRejection.NotReadyToStart] = RoomRejectionReason.NotReadyToStart,
            [RoomRejection.MatchStarted] = RoomRejectionReason.MatchStarted,
            [RoomRejection.HostNotKickable] = RoomRejectionReason.HostNotKickable,
        };

    public static FaultException<RoomRejectedFault> ToFault(RoomRejectedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        double retryAfterSeconds = Math.Ceiling(rejection.RetryDelay.TotalSeconds);
        var fault = new RoomRejectedFault
        {
            Reason = ToReason(rejection.Rejection),
            RetryAfterSeconds = (int)retryAfterSeconds,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<RoomRejectedFault> ToRoomRejectedFault(GuestAccountException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new RoomRejectedFault
        {
            Reason = RoomRejectionReason.GuestAccount,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static RequestedRoomSettings ToRequestedSettings(RoomOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        GameModeCode gameModeCode = ToGameModeCode(options.GameMode);
        return new RequestedRoomSettings(gameModeCode, options.WallsPerPlayer, options.ClockMinutes);
    }

    public static RoomState ToState(RoomSnapshot room, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(room);

        RoomOptions options = ToOptions(room.Settings);
        int seatCount = room.GetSeatCount();
        RoomMemberState[] members = ContractArray.ConvertAll(room.Members, ToMemberState);
        Func<InvitationSnapshot, RoomInviteeState> toInviteeState = invitation => ToInviteeState(invitation, now);
        RoomInviteeState[] invitees = ContractArray.ConvertAll(room.Invitations, toInviteeState);
        return new RoomState
        {
            Code = room.Identity.Code,
            Options = options,
            SeatCount = seatCount,
            Members = members,
            Invitees = invitees,
            Version = room.Version,
        };
    }

    public static RoomInvitationNotification ToRoomInvitationNotification(
        RoomSnapshot room,
        InvitationSnapshot invitation,
        DateTime now)
    {
        ArgumentNullException.ThrowIfNull(room);
        ArgumentNullException.ThrowIfNull(invitation);

        RoomOptions options = ToOptions(room.Settings);
        return new RoomInvitationNotification
        {
            OccurredAt = now,
            HostNickname = room.GetHost().Nickname,
            Options = options,
            RemainingSeconds = CountRemainingSeconds(invitation, now),
        };
    }

    public static RoomInvitationEndedNotification ToRoomInvitationEndedNotification(
        EndedInvitation endedInvitation,
        DateTime now)
    {
        ArgumentNullException.ThrowIfNull(endedInvitation);

        RoomInvitationEndReason reason = ToEndReason(endedInvitation.Reason);
        return new RoomInvitationEndedNotification
        {
            OccurredAt = now,
            HostNickname = endedInvitation.Room.GetHost().Nickname,
            InviteeNickname = endedInvitation.Invitation.Nickname,
            Reason = reason,
        };
    }

    public static FaultException<RoomInvitationRejectedFault> ToFault(RoomInvitationRejectedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        double remainingSeconds = Math.Ceiling(rejection.RemainingTime.TotalSeconds);
        var fault = new RoomInvitationRejectedFault
        {
            Reason = ToInvitationReason(rejection.Rejection),
            RemainingSeconds = (int)remainingSeconds,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<RoomInvitationRejectedFault> ToInvitationRejectedFault(GuestAccountException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new RoomInvitationRejectedFault
        {
            Reason = RoomInvitationRejectionReason.GuestAccount,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static OwnRoomResult ToOwnRoomResult(Lookup<RoomSnapshot> foundRoom, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(foundRoom);

        if (!foundRoom.IsFound)
        {
            return new OwnRoomResult { IsInRoom = false };
        }

        RoomSnapshot room = foundRoom.GetValue();
        RoomState state = ToState(room, now);
        return new OwnRoomResult
        {
            IsInRoom = true,
            Room = state,
        };
    }

    public static RoomUpdatedNotification ToUpdatedNotification(RoomSnapshot room, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(room);

        RoomState state = ToState(room, now);
        return new RoomUpdatedNotification
        {
            OccurredAt = now,
            Room = state,
        };
    }

    public static RoomClosedNotification ToClosedNotification(
        RoomSnapshot room,
        RoomClosedReason reason,
        DateTime now)
    {
        ArgumentNullException.ThrowIfNull(room);

        return new RoomClosedNotification
        {
            OccurredAt = now,
            Code = room.Identity.Code,
            Reason = reason,
        };
    }

    private static RoomRejectionReason ToReason(RoomRejection rejection)
    {
        bool isKnownRejection = _reasonsByRejection.TryGetValue(rejection, out RoomRejectionReason reason);
        if (!isKnownRejection)
        {
            throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported room rejection.");
        }

        return reason;
    }

    private static GameModeCode ToGameModeCode(RoomGameMode gameMode)
    {
        return gameMode switch
        {
            RoomGameMode.Classic => GameModeCode.Classic,
            RoomGameMode.FourPlayers => GameModeCode.FourPlayers,
            RoomGameMode.Quick => GameModeCode.Quick,
            _ => throw new ArgumentOutOfRangeException(nameof(gameMode), gameMode, "Unsupported room game mode."),
        };
    }

    private static RoomOptions ToOptions(RoomSettings settings)
    {
        RoomGameMode gameMode = ToRoomGameMode(settings.GameMode.Code);
        return new RoomOptions
        {
            GameMode = gameMode,
            WallsPerPlayer = settings.WallsPerPlayer,
            ClockMinutes = settings.ClockMinutes,
        };
    }

    private static RoomInviteeState ToInviteeState(InvitationSnapshot invitation, DateTime now)
    {
        return new RoomInviteeState
        {
            Nickname = invitation.Nickname,
            RemainingSeconds = CountRemainingSeconds(invitation, now),
            IconId = invitation.Avatar.IconId,
            PhotoId = invitation.Avatar.PhotoId,
        };
    }

    private static int CountRemainingSeconds(InvitationSnapshot invitation, DateTime now)
    {
        TimeSpan remainingTime = invitation.ExpiresAt - now;
        double remainingSeconds = Math.Ceiling(remainingTime.TotalSeconds);
        double shownSeconds = Math.Max(remainingSeconds, NoRemainingSeconds);
        return (int)shownSeconds;
    }

    private static RoomInvitationEndReason ToEndReason(ApplicationEndReason reason)
    {
        RoomInvitationEndReason endReason = _endReasonsByReason.GetValueOrDefault(reason, NoEndReason);
        if (endReason == NoEndReason)
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported invitation end reason.");
        }

        return endReason;
    }

    private static RoomInvitationRejectionReason ToInvitationReason(RoomInvitationRejection rejection)
    {
        RoomInvitationRejectionReason reason = _invitationReasonsByRejection.GetValueOrDefault(
            rejection,
            NoInvitationReason);
        if (reason == NoInvitationReason)
        {
            throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported invitation rejection.");
        }

        return reason;
    }

    private static RoomGameMode ToRoomGameMode(GameModeCode code)
    {
        return code switch
        {
            GameModeCode.Classic => RoomGameMode.Classic,
            GameModeCode.FourPlayers => RoomGameMode.FourPlayers,
            GameModeCode.Quick => RoomGameMode.Quick,
            _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Unsupported game mode code."),
        };
    }

    private static RoomMemberState ToMemberState(RoomMemberSnapshot member)
    {
        return new RoomMemberState
        {
            Nickname = member.Nickname,
            SeatIndex = member.SeatIndex,
            IsReady = member.IsReady,
            IsHost = member.IsHost,
            IsAway = member.IsAway,
            IconId = member.Avatar.IconId,
            PhotoId = member.Avatar.PhotoId,
        };
    }
}
