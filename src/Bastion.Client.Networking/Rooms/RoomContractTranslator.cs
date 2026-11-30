using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Client.Networking.Channels;
using Bastion.Contracts.Notifications;
using Bastion.Contracts.Rooms;

namespace Bastion.Client.Networking.Rooms;

public static class RoomContractTranslator
{
    private const string MissingOwnRoomMessage = "The reply says the player is in a room but carries no room.";

    private static readonly IReadOnlyDictionary<RoomRejectionReason, RoomRejection> _rejectionsByReason =
        new Dictionary<RoomRejectionReason, RoomRejection>
        {
            [RoomRejectionReason.NotificationsUnavailable] = RoomRejection.NotificationsUnavailable,
            [RoomRejectionReason.UnfinishedMatch] = RoomRejection.UnfinishedMatch,
            [RoomRejectionReason.SearchingMatch] = RoomRejection.SearchingMatch,
            [RoomRejectionReason.InRoom] = RoomRejection.InRoom,
            [RoomRejectionReason.InvalidOptions] = RoomRejection.InvalidOptions,
            [RoomRejectionReason.RoomNotFound] = RoomRejection.RoomNotFound,
            [RoomRejectionReason.RoomFull] = RoomRejection.RoomFull,
            [RoomRejectionReason.Kicked] = RoomRejection.Kicked,
            [RoomRejectionReason.TooManyAttempts] = RoomRejection.TooManyAttempts,
            [RoomRejectionReason.TooManyPlayers] = RoomRejection.TooManyPlayers,
            [RoomRejectionReason.NotInRoom] = RoomRejection.NotInRoom,
            [RoomRejectionReason.NotHost] = RoomRejection.NotHost,
            [RoomRejectionReason.NotReadyToStart] = RoomRejection.NotReadyToStart,
            [RoomRejectionReason.MatchStarted] = RoomRejection.MatchStarted,
            [RoomRejectionReason.HostNotKickable] = RoomRejection.HostNotKickable,
            [RoomRejectionReason.GuestAccount] = RoomRejection.GuestAccount,
        };

    public static RoomOptions ToRoomOptions(PrivateRoomOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        RoomGameMode gameMode = ToRoomGameMode(options.GameMode);
        return new RoomOptions
        {
            GameMode = gameMode,
            WallsPerPlayer = options.WallsPerPlayer,
            ClockMinutes = options.ClockMinutes,
        };
    }

    public static OwnRoom ToOwnRoom(OwnRoomResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (!result.IsInRoom)
        {
            return OwnRoom.CreateOutsideRoom();
        }

        RoomState state = result.Room ?? throw new ServerErrorException(MissingOwnRoomMessage);
        PrivateRoom room = ToPrivateRoom(state);
        return OwnRoom.CreateInRoom(room);
    }

    public static PrivateRoom ToPrivateRoom(RoomState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        string code = state.Code ?? string.Empty;
        RoomOptions options = state.Options ?? new RoomOptions();
        PrivateRoomOptions privateOptions = ToPrivateRoomOptions(options);
        RoomMemberState[] stateMembers = state.Members ?? Array.Empty<RoomMemberState>();
        IEnumerable<PrivateRoomMember> seatedMembers = stateMembers
            .Select(ToMember)
            .OrderBy(member => member.SeatIndex);
        List<PrivateRoomMember> members = [.. seatedMembers];
        RoomInviteeState[] stateInvitees = state.Invitees ?? Array.Empty<RoomInviteeState>();
        IEnumerable<PrivateRoomInvitee> invitees = stateInvitees.Select(ToInvitee);
        return new PrivateRoom
        {
            Code = code,
            Options = privateOptions,
            SeatCount = state.SeatCount,
            Members = members,
            Invitees = [.. invitees],
        };
    }

    public static PrivateRoomOptions ToPrivateRoomOptions(RoomOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        PrivateRoomGameMode gameMode = ToPrivateRoomGameMode(options.GameMode);
        return new PrivateRoomOptions(gameMode, options.WallsPerPlayer, options.ClockMinutes);
    }

    public static RoomCloseReason ToCloseReason(RoomClosedReason reason)
    {
        switch (reason)
        {
            case RoomClosedReason.HostLeft:
                return RoomCloseReason.HostLeft;
            case RoomClosedReason.Kicked:
                return RoomCloseReason.Kicked;
            default:
                throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported room closed reason.");
        }
    }

    public static RoomRejection ToRejection(RoomRejectionReason reason)
    {
        bool isKnownReason = _rejectionsByReason.TryGetValue(reason, out RoomRejection rejection);
        if (!isKnownReason)
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported room rejection reason.");
        }

        return rejection;
    }

    private static RoomGameMode ToRoomGameMode(PrivateRoomGameMode gameMode)
    {
        switch (gameMode)
        {
            case PrivateRoomGameMode.Classic:
                return RoomGameMode.Classic;
            case PrivateRoomGameMode.FourPlayers:
                return RoomGameMode.FourPlayers;
            case PrivateRoomGameMode.Quick:
                return RoomGameMode.Quick;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(gameMode),
                    gameMode,
                    "Unsupported private room game mode.");
        }
    }

    private static PrivateRoomGameMode ToPrivateRoomGameMode(RoomGameMode gameMode)
    {
        switch (gameMode)
        {
            case RoomGameMode.Classic:
                return PrivateRoomGameMode.Classic;
            case RoomGameMode.FourPlayers:
                return PrivateRoomGameMode.FourPlayers;
            case RoomGameMode.Quick:
                return PrivateRoomGameMode.Quick;
            default:
                throw new ArgumentOutOfRangeException(nameof(gameMode), gameMode, "Unsupported room game mode.");
        }
    }

    private static PrivateRoomInvitee ToInvitee(RoomInviteeState invitee)
    {
        string nickname = invitee.Nickname ?? string.Empty;
        return new PrivateRoomInvitee
        {
            Nickname = nickname,
            RemainingTime = TimeSpan.FromSeconds(invitee.RemainingSeconds),
        };
    }

    private static PrivateRoomMember ToMember(RoomMemberState member)
    {
        string nickname = member.Nickname ?? string.Empty;
        return new PrivateRoomMember
        {
            Nickname = nickname,
            SeatIndex = member.SeatIndex,
            IsReady = member.IsReady,
            IsHost = member.IsHost,
        };
    }
}
