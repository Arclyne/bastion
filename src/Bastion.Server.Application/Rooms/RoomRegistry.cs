using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Bastion.Domain.Common;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Rooms.Invitations;

namespace Bastion.Server.Application.Rooms;

public sealed class RoomRegistry : IRoomRegistry
{
    private const int NoInvitations = 0;
    private const int NoAccountId = 0;

    private readonly Lock _roomsLock = new();
    private readonly Dictionary<string, WaitingRoom> _roomsByCode = [];
    private readonly Dictionary<int, WaitingRoom> _roomsByAccountId = [];
    private readonly Dictionary<int, FailedCodeAttemptHistory> _attemptHistoriesByAccountId = [];
    private readonly IRoomCodeGenerator _codeGenerator;

    public RoomRegistry(IRoomCodeGenerator codeGenerator)
    {
        ArgumentNullException.ThrowIfNull(codeGenerator);

        _codeGenerator = codeGenerator;
    }

    public bool IsInRoom(int accountId)
    {
        lock (_roomsLock)
        {
            return _roomsByAccountId.ContainsKey(accountId);
        }
    }

    public string CreateUnusedCode()
    {
        lock (_roomsLock)
        {
            string createdCode = _codeGenerator.CreateCode();
            if (_roomsByCode.ContainsKey(createdCode))
            {
                return string.Empty;
            }

            return createdCode;
        }
    }

    public bool TryOpen(WaitingRoom room)
    {
        ArgumentNullException.ThrowIfNull(room);

        lock (_roomsLock)
        {
            if (_roomsByAccountId.ContainsKey(room.HostAccountId) || _roomsByCode.ContainsKey(room.Identity.Code))
            {
                return false;
            }

            _roomsByCode.Add(room.Identity.Code, room);
            _roomsByAccountId.Add(room.HostAccountId, room);
            return true;
        }
    }

    public RoomSnapshot Admit(string code, RoomMember member, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(member);

        lock (_roomsLock)
        {
            WaitingRoom room = ClaimRoomToJoin(code, member.AccountId, now);
            room.Admit(member);
            _roomsByAccountId.Add(member.AccountId, room);
            return RoomSnapshot.Capture(room);
        }
    }

    public void ForgiveFailedCode(int accountId, DateTime attemptedAt)
    {
        lock (_roomsLock)
        {
            FailedCodeAttemptHistory attemptHistory = GetAttemptHistory(accountId);
            attemptHistory.Forgive(attemptedAt);
            ForgetEmptyHistory(accountId, attemptHistory);
        }
    }

    public bool HasUsedUpCodeAttempts(int accountId, DateTime now)
    {
        lock (_roomsLock)
        {
            FailedCodeAttemptHistory? attemptHistory = _attemptHistoriesByAccountId.GetValueOrDefault(accountId);
            return attemptHistory is not null && attemptHistory.IsLimitReached(now);
        }
    }

    public RoomSnapshot SetReady(int accountId, bool isReady)
    {
        lock (_roomsLock)
        {
            WaitingRoom room = GetRoomOf(accountId);
            room.SetReady(accountId, isReady);
            return RoomSnapshot.Capture(room);
        }
    }

    public RoomSnapshot FindHostedRoom(int accountId)
    {
        lock (_roomsLock)
        {
            WaitingRoom room = GetHostedRoom(accountId);
            return RoomSnapshot.Capture(room);
        }
    }

    public RoomSnapshot ChangeSettings(int accountId, RoomSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        lock (_roomsLock)
        {
            WaitingRoom room = GetHostedRoom(accountId);
            if (!room.CanSeatAllMembers(settings))
            {
                throw new RoomRejectedException(RoomRejection.TooManyPlayers);
            }

            room.ChangeSettings(settings);
            return RoomSnapshot.Capture(room);
        }
    }

    public RoomKick Kick(int hostAccountId, string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        lock (_roomsLock)
        {
            WaitingRoom room = GetHostedRoom(hostAccountId);
            Lookup<RoomMember> foundMember = room.FindMember(nickname);
            if (!foundMember.IsFound)
            {
                return KickDepartedMember(room, nickname);
            }

            int kickedAccountId = foundMember.GetValue().AccountId;
            if (room.IsHost(kickedAccountId))
            {
                throw new RoomRejectedException(RoomRejection.HostNotKickable);
            }

            room.Kick(kickedAccountId);
            _roomsByAccountId.Remove(kickedAccountId);
            return new RoomKick
            {
                Room = RoomSnapshot.Capture(room),
                IsMemberKicked = true,
                KickedAccountId = kickedAccountId,
            };
        }
    }

    public Lookup<RoomDeparture> Leave(int accountId)
    {
        lock (_roomsLock)
        {
            WaitingRoom? room = _roomsByAccountId.GetValueOrDefault(accountId);
            if (room is null)
            {
                return Lookup.Missing<RoomDeparture>($"AccountId={accountId}");
            }

            if (room.IsStarting)
            {
                room.LeaveDuringStart(accountId);
                return Lookup.Missing<RoomDeparture>($"StartingRoomId={room.Identity.RoomId}");
            }

            RoomDeparture departure = Depart(room, accountId);
            return Lookup.Found(departure);
        }
    }

    public Lookup<RoomSnapshot> MarkDisconnected(int accountId, DateTime disconnectedAt)
    {
        lock (_roomsLock)
        {
            WaitingRoom? room = _roomsByAccountId.GetValueOrDefault(accountId);
            if (room is null)
            {
                return Lookup.Missing<RoomSnapshot>($"AccountId={accountId}");
            }

            room.MarkDisconnected(accountId, disconnectedAt);
            var roomWithAbsence = RoomSnapshot.Capture(room);
            return Lookup.Found(roomWithAbsence);
        }
    }

    public Lookup<RoomSnapshot> MarkReconnected(int accountId)
    {
        lock (_roomsLock)
        {
            WaitingRoom? room = _roomsByAccountId.GetValueOrDefault(accountId);
            if (room is null || !room.IsAway(accountId))
            {
                return Lookup.Missing<RoomSnapshot>($"AwayAccountId={accountId}");
            }

            room.MarkReconnected(accountId);
            var roomWithReturn = RoomSnapshot.Capture(room);
            return Lookup.Found(roomWithReturn);
        }
    }

    public IReadOnlyList<RoomDeparture> RemoveLostMembers(DateTime now)
    {
        lock (_roomsLock)
        {
            List<RoomDeparture> departures = [];
            foreach (WaitingRoom room in ListWaitingRooms())
            {
                IEnumerable<RoomMember> lostMembersWithHostLast = room.ListLostMembers(now)
                    .OrderBy(member => room.IsHost(member.AccountId));
                foreach (RoomMember lostMember in lostMembersWithHostLast)
                {
                    RoomDeparture departure = Depart(room, lostMember.AccountId);
                    departures.Add(departure);
                }
            }

            return departures;
        }
    }

    public IReadOnlyList<RoomSnapshot> RemoveIdleRooms(DateTime now)
    {
        lock (_roomsLock)
        {
            List<RoomSnapshot> closedRooms = [];
            foreach (WaitingRoom room in ListWaitingRooms())
            {
                room.NoteChanges(now);
                if (room.IsIdle(now))
                {
                    RemoveRoom(room);
                    var closedRoom = RoomSnapshot.Capture(room);
                    closedRooms.Add(closedRoom);
                }
            }

            return closedRooms;
        }
    }

    public Lookup<RoomSnapshot> FindRoomOf(int accountId)
    {
        lock (_roomsLock)
        {
            WaitingRoom? room = _roomsByAccountId.GetValueOrDefault(accountId);
            if (room is null)
            {
                return Lookup.Missing<RoomSnapshot>($"AccountId={accountId}");
            }

            var ownRoom = RoomSnapshot.Capture(room);
            return Lookup.Found(ownRoom);
        }
    }

    public RoomSnapshot BeginStart(int hostAccountId)
    {
        lock (_roomsLock)
        {
            WaitingRoom room = GetHostedRoom(hostAccountId);
            if (!room.IsReadyToStart())
            {
                throw new RoomRejectedException(RoomRejection.NotReadyToStart);
            }

            room.BeginStart();
            return RoomSnapshot.Capture(room);
        }
    }

    public void CompleteStart(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        lock (_roomsLock)
        {
            RemoveRoom(_roomsByCode[code]);
        }
    }

    public IReadOnlyList<int> CancelStart(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        lock (_roomsLock)
        {
            return _roomsByCode[code].CancelStart();
        }
    }

    public RoomSnapshot Invite(int hostAccountId, RoomInvitation invitation, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(invitation);

        lock (_roomsLock)
        {
            WaitingRoom room = GetHostedRoom(hostAccountId);
            int inviteeAccountId = invitation.Invitee.AccountId;
            Lookup<RoomInvitation> foundInvitation = room.FindInvitation(inviteeAccountId);
            if (foundInvitation.IsFound)
            {
                TimeSpan remainingTime = foundInvitation.GetValue().GetRemainingTime(now);
                throw new RoomInvitationRejectedException(RoomInvitationRejection.AlreadyInvited, remainingTime);
            }

            if (_roomsByAccountId.ContainsKey(inviteeAccountId))
            {
                throw new RoomInvitationRejectedException(RoomInvitationRejection.FriendInRoom);
            }

            if (room.IsFull())
            {
                throw new RoomRejectedException(RoomRejection.RoomFull);
            }

            room.Invite(invitation);
            return RoomSnapshot.Capture(room);
        }
    }

    public EndedInvitation AdmitInvitee(string hostNickname, int inviteeAccountId, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(hostNickname);

        lock (_roomsLock)
        {
            WaitingRoom room = GetInvitingRoom(hostNickname, inviteeAccountId);
            RoomInvitation invitation = room.FindInvitation(inviteeAccountId).GetValue();
            if (invitation.IsExpiredAt(now))
            {
                throw new RoomInvitationRejectedException(RoomInvitationRejection.NoLongerValid);
            }

            if (_roomsByAccountId.ContainsKey(inviteeAccountId))
            {
                throw new RoomRejectedException(RoomRejection.InRoom);
            }

            var acceptedInvitation = InvitationSnapshot.Capture(invitation);
            room.AdmitInvitee(inviteeAccountId);
            _roomsByAccountId.Add(inviteeAccountId, room);
            var joinedRoom = RoomSnapshot.Capture(room);
            return new EndedInvitation(joinedRoom, acceptedInvitation, RoomInvitationEndReason.Accepted);
        }
    }

    public EndedInvitation DeclineInvitation(string hostNickname, int inviteeAccountId)
    {
        ArgumentNullException.ThrowIfNull(hostNickname);

        lock (_roomsLock)
        {
            WaitingRoom room = GetInvitingRoom(hostNickname, inviteeAccountId);
            RoomInvitation invitation = room.FindInvitation(inviteeAccountId).GetValue();
            room.WithdrawInvitation(inviteeAccountId);
            var remainingRoom = RoomSnapshot.Capture(room);
            var declinedInvitation = InvitationSnapshot.Capture(invitation);
            return new EndedInvitation(remainingRoom, declinedInvitation, RoomInvitationEndReason.Declined);
        }
    }

    public IReadOnlyList<EndedInvitation> RemoveExpiredInvitations(DateTime now)
    {
        lock (_roomsLock)
        {
            List<EndedInvitation> endedInvitations = [];
            foreach (WaitingRoom room in _roomsByCode.Values)
            {
                IReadOnlyList<RoomInvitation> expiredInvitations = room.RemoveExpiredInvitations(now);
                AddEndedInvitations(endedInvitations, room, expiredInvitations);
            }

            return endedInvitations;
        }
    }

    public IReadOnlyList<EndedInvitation> RemoveInvitationsTo(int inviteeAccountId)
    {
        lock (_roomsLock)
        {
            List<EndedInvitation> endedInvitations = [];
            IEnumerable<WaitingRoom> invitingRooms = _roomsByCode.Values
                .Where(room => room.HasInvited(inviteeAccountId));
            foreach (WaitingRoom room in invitingRooms)
            {
                RoomInvitation invitation = room.FindInvitation(inviteeAccountId).GetValue();
                room.WithdrawInvitation(inviteeAccountId);
                AddEndedInvitations(endedInvitations, room, [invitation]);
            }

            return endedInvitations;
        }
    }

    private List<WaitingRoom> ListWaitingRooms()
    {
        IEnumerable<WaitingRoom> waitingRooms = _roomsByCode.Values.Where(room => !room.IsStarting);
        return [.. waitingRooms];
    }

    private RoomDeparture Depart(WaitingRoom room, int accountId)
    {
        if (!room.IsHost(accountId))
        {
            room.Remove(accountId);
            _roomsByAccountId.Remove(accountId);
            var remainingRoom = RoomSnapshot.Capture(room);
            return new RoomDeparture(accountId, remainingRoom, isRoomClosed: false);
        }

        if (room.Members.Count > 1)
        {
            return HandOver(room);
        }

        RemoveRoom(room);
        var closedRoom = RoomSnapshot.Capture(room);
        return new RoomDeparture(accountId, closedRoom, isRoomClosed: true);
    }

    private RoomDeparture HandOver(WaitingRoom room)
    {
        int formerHostAccountId = room.HostAccountId;
        var roomBeforeHandOver = RoomSnapshot.Capture(room);
        room.PassHostToNextMember();
        _roomsByAccountId.Remove(formerHostAccountId);
        IEnumerable<EndedInvitation> withdrawnInvitations = roomBeforeHandOver.Invitations.Select(
            invitation => new EndedInvitation(roomBeforeHandOver, invitation, RoomInvitationEndReason.Withdrawn));
        var handedOverRoom = RoomSnapshot.Capture(room);
        return new RoomDeparture(formerHostAccountId, handedOverRoom, isRoomClosed: false)
        {
            WithdrawnInvitations = [.. withdrawnInvitations],
        };
    }

    private static RoomKick KickDepartedMember(WaitingRoom room, string nickname)
    {
        Lookup<int> foundAccountId = room.FindDepartedAccountId(nickname);
        if (foundAccountId.IsFound)
        {
            room.Kick(foundAccountId.GetValue());
        }

        return new RoomKick
        {
            Room = RoomSnapshot.Capture(room),
            IsMemberKicked = false,
            KickedAccountId = NoAccountId,
        };
    }

    private static void AddEndedInvitations(
        List<EndedInvitation> endedInvitations,
        WaitingRoom room,
        IReadOnlyList<RoomInvitation> removedInvitations)
    {
        if (removedInvitations.Count == NoInvitations)
        {
            return;
        }

        var remainingRoom = RoomSnapshot.Capture(room);
        foreach (RoomInvitation invitation in removedInvitations)
        {
            var endedInvitation = InvitationSnapshot.Capture(invitation);
            var ended = new EndedInvitation(remainingRoom, endedInvitation, RoomInvitationEndReason.Expired);
            endedInvitations.Add(ended);
        }
    }

    private WaitingRoom GetInvitingRoom(string hostNickname, int inviteeAccountId)
    {
        return _roomsByCode.Values.FirstOrDefault(
                candidate => candidate.IsHostNamed(hostNickname) && candidate.HasInvited(inviteeAccountId))
            ?? throw new RoomInvitationRejectedException(RoomInvitationRejection.NoLongerValid);
    }

    private WaitingRoom ClaimRoomToJoin(string code, int accountId, DateTime now)
    {
        if (_roomsByAccountId.ContainsKey(accountId))
        {
            throw new RoomRejectedException(RoomRejection.InRoom);
        }

        FailedCodeAttemptHistory attemptHistory = GetAttemptHistory(accountId);
        if (attemptHistory.IsLimitReached(now))
        {
            throw new RoomRejectedException(RoomRejection.TooManyAttempts, attemptHistory.GetRetryDelay(now));
        }

        WaitingRoom? room = _roomsByCode.GetValueOrDefault(code);
        if (room is null)
        {
            attemptHistory.Record(now);
            throw new OpenRoomNotFoundException();
        }

        ForgetEmptyHistory(accountId, attemptHistory);
        if (room.HasKicked(accountId))
        {
            throw new RoomRejectedException(RoomRejection.Kicked);
        }

        if (room.IsFull())
        {
            throw new RoomRejectedException(RoomRejection.RoomFull);
        }

        return room;
    }

    private FailedCodeAttemptHistory GetAttemptHistory(int accountId)
    {
        FailedCodeAttemptHistory? attemptHistory = _attemptHistoriesByAccountId.GetValueOrDefault(accountId);
        if (attemptHistory is null)
        {
            attemptHistory = new FailedCodeAttemptHistory();
            _attemptHistoriesByAccountId.Add(accountId, attemptHistory);
        }

        return attemptHistory;
    }

    private void ForgetEmptyHistory(int accountId, FailedCodeAttemptHistory attemptHistory)
    {
        if (!attemptHistory.HasAttempts())
        {
            _attemptHistoriesByAccountId.Remove(accountId);
        }
    }

    private WaitingRoom GetHostedRoom(int accountId)
    {
        WaitingRoom room = GetRoomOf(accountId);
        if (!room.IsHost(accountId))
        {
            throw new RoomRejectedException(RoomRejection.NotHost);
        }

        return room;
    }

    private WaitingRoom GetRoomOf(int accountId)
    {
        WaitingRoom room = _roomsByAccountId.GetValueOrDefault(accountId)
            ?? throw new RoomRejectedException(RoomRejection.NotInRoom);
        if (room.IsStarting)
        {
            throw new RoomRejectedException(RoomRejection.MatchStarted);
        }

        return room;
    }

    private void RemoveRoom(WaitingRoom room)
    {
        _roomsByCode.Remove(room.Identity.Code);
        foreach (RoomMember member in room.Members)
        {
            _roomsByAccountId.Remove(member.AccountId);
        }
    }
}
