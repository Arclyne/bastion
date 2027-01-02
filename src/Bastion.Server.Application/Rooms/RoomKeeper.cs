using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Matchmaking.Creation;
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

    public RoomKeeper(
        IRoomRegistry roomRegistry,
        IRoomRepository roomRepository,
        IRoomNotifier roomNotifier,
        IPrivateMatchCreator matchCreator,
        IMatchmakingNotifier matchmakingNotifier)
    {
        ArgumentNullException.ThrowIfNull(roomRegistry);
        ArgumentNullException.ThrowIfNull(roomRepository);
        ArgumentNullException.ThrowIfNull(roomNotifier);
        ArgumentNullException.ThrowIfNull(matchCreator);
        ArgumentNullException.ThrowIfNull(matchmakingNotifier);

        _roomRegistry = roomRegistry;
        _roomRepository = roomRepository;
        _roomNotifier = roomNotifier;
        _matchCreator = matchCreator;
        _matchmakingNotifier = matchmakingNotifier;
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

        RoomSnapshot hostedRoom = _roomRegistry.FindHostedRoom(accountId);
        if (!hostedRoom.CanSeatAllMembers(settings))
        {
            throw new RoomRejectedException(RoomRejection.TooManyPlayers);
        }

        _roomRepository.ChangeRoomSettings(hostedRoom.Identity.RoomId, settings, now);
        RoomSnapshot room = _roomRegistry.ChangeSettings(accountId, settings);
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

        RoomDeparture departure = foundDeparture.GetValue();
        if (!departure.IsRoomClosed)
        {
            NotifyWithdrawnInvitations(departure.WithdrawnInvitations);
            _roomNotifier.NotifyRoomUpdated(departure.Room, accountId);
            return;
        }

        _roomNotifier.NotifyRoomClosed(departure.Room, accountId);
        WithdrawInvitations(departure.Room);
        _roomRepository.CloseRoom(departure.Room.Identity.RoomId, now);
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
