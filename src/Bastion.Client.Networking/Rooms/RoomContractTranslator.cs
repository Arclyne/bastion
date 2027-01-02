using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Profiles;
using Bastion.Contracts.Notifications.Rooms;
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
        RoomMemberState[] stateMembers = state.Members ?? [];
        IEnumerable<PrivateRoomMember> seatedMembers = stateMembers
            .Select(ToMember)
            .OrderBy(member => member.SeatIndex);
        List<PrivateRoomMember> members = [.. seatedMembers];
        RoomInviteeState[] stateInvitees = state.Invitees ?? [];
        IEnumerable<PrivateRoomInvitee> invitees = stateInvitees.Select(ToInvitee);
        return new PrivateRoom
        {
            Code = code,
            Options = privateOptions,
            SeatCount = state.SeatCount,
            Members = members,
            Invitees = [.. invitees],
            Version = state.Version,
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
        return reason switch
        {
            RoomClosedReason.HostLeft => RoomCloseReason.HostLeft,
            RoomClosedReason.Kicked => RoomCloseReason.Kicked,
            RoomClosedReason.Idle => RoomCloseReason.Idle,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported room closed reason."),
        };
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
        return gameMode switch
        {
            PrivateRoomGameMode.Classic => RoomGameMode.Classic,
            PrivateRoomGameMode.FourPlayers => RoomGameMode.FourPlayers,
            PrivateRoomGameMode.Quick => RoomGameMode.Quick,
            _ => throw new ArgumentOutOfRangeException(
                                nameof(gameMode),
                                gameMode,
                                "Unsupported private room game mode."),
        };
    }

    private static PrivateRoomGameMode ToPrivateRoomGameMode(RoomGameMode gameMode)
    {
        return gameMode switch
        {
            RoomGameMode.Classic => PrivateRoomGameMode.Classic,
            RoomGameMode.FourPlayers => PrivateRoomGameMode.FourPlayers,
            RoomGameMode.Quick => PrivateRoomGameMode.Quick,
            _ => throw new ArgumentOutOfRangeException(nameof(gameMode), gameMode, "Unsupported room game mode."),
        };
    }

    private static PrivateRoomInvitee ToInvitee(RoomInviteeState invitee)
    {
        string nickname = invitee.Nickname ?? string.Empty;
        return new PrivateRoomInvitee
        {
            Nickname = nickname,
            Avatar = new PlayerAvatar(invitee.IconId, invitee.PhotoId ?? string.Empty),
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
            IsAway = member.IsAway,
            Avatar = new PlayerAvatar(member.IconId, member.PhotoId ?? string.Empty),
        };
    }
}
