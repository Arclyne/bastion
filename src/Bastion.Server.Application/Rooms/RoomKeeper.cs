using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Matchmaking.Creation;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Application.Rooms.Invitations;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Application.Rooms;

public sealed class RoomKeeper : IRoomKeeper
{
    public const int MaximumCodeDraws = 10;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(RoomKeeper));

    private readonly IRoomRegistry _roomRegistry;
    private readonly IRoomRepository _roomRepository;
    private readonly IRoomNotifier _roomNotifier;
    private readonly IPrivateMatchCreator _matchCreator;
    private readonly IMatchmakingNotifier _matchmakingNotifier;
    private readonly IMatchmakingPool _matchmakingPool;

    public RoomKeeper(
        IRoomRegistry roomRegistry,
        IRoomRepository roomRepository,
        IRoomNotifier roomNotifier,
        IPrivateMatchCreator matchCreator,
        IMatchmakingNotifier matchmakingNotifier,
        IMatchmakingPool matchmakingPool)
    {
        ArgumentNullException.ThrowIfNull(roomRegistry);
        ArgumentNullException.ThrowIfNull(roomRepository);
        ArgumentNullException.ThrowIfNull(roomNotifier);
        ArgumentNullException.ThrowIfNull(matchCreator);
        ArgumentNullException.ThrowIfNull(matchmakingNotifier);
        ArgumentNullException.ThrowIfNull(matchmakingPool);

        _roomRegistry = roomRegistry;
        _roomRepository = roomRepository;
        _roomNotifier = roomNotifier;
        _matchCreator = matchCreator;
        _matchmakingNotifier = matchmakingNotifier;
        _matchmakingPool = matchmakingPool;
    }

    public RoomSnapshot Open(ConnectedPlayer host, RoomSettings settings, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(settings);

        string code = CreateFreeCode();
        var opening = new RoomOpening(code, host.AccountId, now);
        var storedRoom = Room.Open(opening, settings);
        int roomId = _roomRepository.AddRoom(storedRoom);
        var identity = new RoomIdentity(roomId, code);
        var hostMember = new RoomMember(host.AccountId, host.Nickname)
        {
            Avatar = host.Avatar,
        };
        var room = new WaitingRoom(identity, settings, hostMember);
        var openedRoom = RoomSnapshot.Capture(room);
        if (!_roomRegistry.TryOpen(room))
        {
            _roomRepository.CloseRoom(roomId, now);
            throw new RoomRejectedException(RoomRejection.InRoom);
        }

        LeaveUnlessFree(host.AccountId, now);
        EndInvitationsTo(host.AccountId);
        return openedRoom;
    }

    public RoomSnapshot Join(ConnectedPlayer player, string code, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(code);

        var member = new RoomMember(player.AccountId, player.Nickname)
        {
            Avatar = player.Avatar,
        };
        RoomSnapshot room = AdmitToOpenRoom(member, code, now);
        LeaveUnlessFree(player.AccountId, now);
        _roomNotifier.NotifyRoomUpdated(room, player.AccountId);
        EndInvitationsTo(player.AccountId);
        return room;
    }

    public RoomSnapshot SetReady(int accountId, bool isReady)
    {
        RoomSnapshot room = _roomRegistry.SetReady(accountId, isReady);
        _roomNotifier.NotifyRoomUpdated(room, accountId);
        return room;
    }

    public RoomSnapshot ChangeSettings(int accountId, RoomSettings settings, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(settings);

        RoomSettings previousSettings = _roomRegistry.FindHostedRoom(accountId).Settings;
        RoomSnapshot room = _roomRegistry.ChangeSettings(accountId, settings);
        SaveSettingsOrRestore(room, previousSettings, now);
        _roomNotifier.NotifyRoomUpdated(room, accountId);
        return room;
    }

    public RoomSnapshot Kick(int hostAccountId, string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        RoomKick kick = _roomRegistry.Kick(hostAccountId, nickname);
        if (kick.IsMemberKicked)
        {
            _logger.Info(
                $"A host kicked a player from their room. RoomId={kick.Room.Identity.RoomId}; "
                + $"HostAccountId={hostAccountId}; KickedAccountId={kick.KickedAccountId}");
            _roomNotifier.NotifyKicked(kick.Room, kick.KickedAccountId);
            _roomNotifier.NotifyRoomUpdated(kick.Room, hostAccountId);
        }

        return kick.Room;
    }

    public int StartMatch(int hostAccountId, DateTime now)
    {
        RoomSnapshot room = _roomRegistry.BeginStart(hostAccountId);
        CreatedMatch createdMatch = CreateMatchOrReopenRoom(room, now);
        _roomRegistry.CompleteStart(room.Identity.Code);
        _matchmakingNotifier.NotifyMatchFound(createdMatch);
        return createdMatch.MatchId;
    }

    public void Leave(int accountId, DateTime now)
    {
        Lookup<RoomDeparture> foundDeparture = _roomRegistry.Leave(accountId);
        if (!foundDeparture.IsFound)
        {
            return;
        }

        AnnounceDeparture(foundDeparture.GetValue(), now);
    }

    public void MarkDisconnected(int accountId, DateTime now)
    {
        Lookup<RoomSnapshot> foundRoom = _roomRegistry.MarkDisconnected(accountId, now);
        if (foundRoom.IsFound)
        {
            _roomNotifier.NotifyRoomUpdated(foundRoom.GetValue(), accountId);
        }
    }

    public Lookup<RoomSnapshot> ReturnToRoom(int accountId)
    {
        if (!_matchmakingNotifier.HasNotificationChannel(accountId))
        {
            return _roomRegistry.FindRoomOf(accountId);
        }

        Lookup<RoomSnapshot> foundRoom = _roomRegistry.MarkReconnected(accountId);
        if (!foundRoom.IsFound)
        {
            return _roomRegistry.FindRoomOf(accountId);
        }

        _roomNotifier.NotifyRoomUpdated(foundRoom.GetValue(), accountId);
        return foundRoom;
    }

    public void LeaveAfterLogout(int accountId, DateTime now)
    {
        Lookup<RoomDeparture> foundDeparture = _roomRegistry.Leave(accountId);
        if (foundDeparture.IsFound)
        {
            AnnounceLostMember(foundDeparture.GetValue(), now);
        }
    }

    public void RemoveLostMembers(DateTime now)
    {
        foreach (RoomDeparture departure in _roomRegistry.RemoveLostMembers(now))
        {
            _logger.Info(
                $"A player did not come back to their room. RoomId={departure.Room.Identity.RoomId}; "
                + $"AccountId={departure.AccountId}");
            AnnounceLostMember(departure, now);
        }
    }

    public void CloseIdleRooms(DateTime now)
    {
        foreach (RoomSnapshot room in _roomRegistry.RemoveIdleRooms(now))
        {
            _logger.Info($"A room was closed after a long time without changes. RoomId={room.Identity.RoomId}");
            _roomNotifier.NotifyIdleRoomClosed(room);
            CloseAbandonedRoom(room, now);
        }
    }

    public Lookup<RoomSnapshot> FindRoomOf(int accountId)
    {
        return _roomRegistry.FindRoomOf(accountId);
    }

    public int CloseRoomsLeftOpen(DateTime now)
    {
        return _roomRepository.CloseOpenRooms(now);
    }

    public RoomSnapshot Invite(int hostAccountId, RoomMember invitee, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(invitee);

        var invitation = new RoomInvitation(invitee, now);
        RoomSnapshot room = _roomRegistry.Invite(hostAccountId, invitation, now);
        InvitationSnapshot sentInvitation = room.GetInvitation(invitee.AccountId);
        _roomNotifier.NotifyInvited(room, sentInvitation);
        _roomNotifier.NotifyRoomUpdated(room, hostAccountId);
        return room;
    }

    public RoomSnapshot JoinInvited(string hostNickname, int inviteeAccountId, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(hostNickname);

        EndedInvitation acceptedInvitation = _roomRegistry.AdmitInvitee(hostNickname, inviteeAccountId, now);
        _roomNotifier.NotifyInvitationEnded(acceptedInvitation);
        _roomNotifier.NotifyRoomUpdated(acceptedInvitation.Room, inviteeAccountId);
        LeaveUnlessFree(inviteeAccountId, now);
        EndInvitationsTo(inviteeAccountId);
        return acceptedInvitation.Room;
    }

    public void DeclineInvitation(string hostNickname, int inviteeAccountId)
    {
        ArgumentNullException.ThrowIfNull(hostNickname);

        EndedInvitation endedInvitation = _roomRegistry.DeclineInvitation(hostNickname, inviteeAccountId);
        _roomNotifier.NotifyInvitationEnded(endedInvitation);
        _roomNotifier.NotifyRoomUpdated(endedInvitation.Room, inviteeAccountId);
    }

    public void ExpireInvitations(DateTime now)
    {
        IReadOnlyList<EndedInvitation> endedInvitations = _roomRegistry.RemoveExpiredInvitations(now);
        AnnounceEndedInvitations(endedInvitations);
    }

    public void EndInvitationsTo(int inviteeAccountId)
    {
        IReadOnlyList<EndedInvitation> endedInvitations = _roomRegistry.RemoveInvitationsTo(inviteeAccountId);
        AnnounceEndedInvitations(endedInvitations);
    }

    private void SaveSettingsOrRestore(RoomSnapshot room, RoomSettings previousSettings, DateTime now)
    {
        try
        {
            _roomRepository.ChangeRoomSettings(room.Identity.RoomId, room.Settings, now);
        }
        catch (RoomRepositoryException)
        {
            bool isRestored = RestoreSettings(room, previousSettings);
            if (isRestored)
            {
                throw;
            }

            _roomRepository.ChangeRoomSettings(room.Identity.RoomId, room.Settings, now);
        }
    }

    private bool RestoreSettings(RoomSnapshot room, RoomSettings previousSettings)
    {
        int hostAccountId = room.GetHost().AccountId;
        try
        {
            RoomSnapshot restoredRoom = _roomRegistry.ChangeSettings(hostAccountId, previousSettings);
            _roomNotifier.NotifyRoomUpdated(restoredRoom, hostAccountId);
            return true;
        }
        catch (RoomRejectedException ex)
        {
            _logger.Warn($"The settings of a room could not be restored. RoomId={room.Identity.RoomId}", ex);
            return false;
        }
    }

    private void CloseAbandonedRoom(RoomSnapshot room, DateTime now)
    {
        try
        {
            _roomRepository.CloseRoom(room.Identity.RoomId, now);
        }
        catch (RoomRepositoryException ex)
        {
            _logger.Error($"An idle room could not be closed. RoomId={room.Identity.RoomId}", ex);
        }
    }

    private void AnnounceLostMember(RoomDeparture departure, DateTime now)
    {
        try
        {
            AnnounceDeparture(departure, now);
        }
        catch (RoomRepositoryException ex)
        {
            _logger.Error($"An abandoned room could not be closed. RoomId={departure.Room.Identity.RoomId}", ex);
        }
    }

    private void AnnounceDeparture(RoomDeparture departure, DateTime now)
    {
        if (!departure.IsRoomClosed)
        {
            NotifyWithdrawnInvitations(departure.WithdrawnInvitations);
            _roomNotifier.NotifyRoomUpdated(departure.Room, departure.AccountId);
            return;
        }

        _roomNotifier.NotifyRoomClosed(departure.Room, departure.AccountId);
        WithdrawInvitations(departure.Room);
        _roomRepository.CloseRoom(departure.Room.Identity.RoomId, now);
    }

    private void LeaveUnlessFree(int accountId, DateTime now)
    {
        if (!_matchmakingNotifier.HasNotificationChannel(accountId))
        {
            Leave(accountId, now);
            throw new RoomRejectedException(RoomRejection.NotificationsUnavailable);
        }

        if (_matchmakingPool.IsSearching(accountId))
        {
            Leave(accountId, now);
            throw new RoomRejectedException(RoomRejection.SearchingMatch);
        }
    }

    private CreatedMatch CreateMatchOrReopenRoom(RoomSnapshot room, DateTime now)
    {
        bool isCreated = false;
        try
        {
            VerifyEveryoneIsConnected(room);
            CreatedMatch createdMatch = _matchCreator.CreateMatch(room, now);
            isCreated = true;
            return createdMatch;
        }
        finally
        {
            if (!isCreated)
            {
                ReopenRoom(room.Identity, now);
            }
        }
    }

    private void VerifyEveryoneIsConnected(RoomSnapshot room)
    {
        if (!room.Members.All(member => _matchmakingNotifier.HasNotificationChannel(member.AccountId)))
        {
            throw new RoomRejectedException(RoomRejection.NotReadyToStart);
        }
    }

    private void ReopenRoom(RoomIdentity identity, DateTime now)
    {
        IReadOnlyList<int> leavingAccountIds = _roomRegistry.CancelStart(identity.Code);
        try
        {
            foreach (int accountId in leavingAccountIds)
            {
                Leave(accountId, now);
            }
        }
        catch (RoomRepositoryException ex)
        {
            _logger.Error($"The room emptied during a failed start could not be closed. RoomId={identity.RoomId}", ex);
        }
    }

    private void AnnounceEndedInvitations(IReadOnlyList<EndedInvitation> endedInvitations)
    {
        foreach (EndedInvitation endedInvitation in endedInvitations)
        {
            _roomNotifier.NotifyInvitationEnded(endedInvitation);
            _roomNotifier.NotifyRoomUpdated(endedInvitation.Room, endedInvitation.Invitation.AccountId);
        }
    }

    private void NotifyWithdrawnInvitations(IReadOnlyList<EndedInvitation> withdrawnInvitations)
    {
        foreach (EndedInvitation withdrawnInvitation in withdrawnInvitations)
        {
            _roomNotifier.NotifyInvitationEnded(withdrawnInvitation);
        }
    }

    private void WithdrawInvitations(RoomSnapshot closedRoom)
    {
        foreach (InvitationSnapshot invitation in closedRoom.Invitations)
        {
            var endedInvitation = new EndedInvitation(closedRoom, invitation, RoomInvitationEndReason.Withdrawn);
            _roomNotifier.NotifyInvitationEnded(endedInvitation);
        }
    }

    private string CreateFreeCode()
    {
        for (int draw = 0; draw < MaximumCodeDraws; draw++)
        {
            string code = _roomRegistry.CreateUnusedCode();
            if (code.Length > 0 && !_roomRepository.IsCodeTaken(code))
            {
                return code;
            }
        }

        throw new RoomCodeUnavailableException();
    }

    private RoomSnapshot AdmitToOpenRoom(RoomMember member, string code, DateTime now)
    {
        try
        {
            return _roomRegistry.Admit(code, member, now);
        }
        catch (OpenRoomNotFoundException ex)
        {
            RoomRejection rejection = GetMissingRoomRejection(code);
            if (rejection == RoomRejection.MatchStarted)
            {
                _roomRegistry.ForgiveFailedCode(member.AccountId, now);
            }
            else if (_roomRegistry.HasUsedUpCodeAttempts(member.AccountId, now))
            {
                _logger.Warn($"A player used up the attempts to guess room codes. AccountId={member.AccountId}");
            }

            throw new RoomRejectedException(rejection, ex);
        }
    }

    private RoomRejection GetMissingRoomRejection(string code)
    {
        if (_roomRepository.IsRoomInMatch(code))
        {
            return RoomRejection.MatchStarted;
        }

        return RoomRejection.RoomNotFound;
    }
}
