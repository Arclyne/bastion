using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;

namespace Bastion.Domain.Rooms;

public sealed class WaitingRoom
{
    private const int FirstSeatIndex = 0;

    private readonly List<RoomMember> _members = [];
    private readonly HashSet<int> _kickedAccountIds = [];
    private readonly Dictionary<string, int> _departedAccountIdsByNickname = [];
    private readonly HashSet<int> _accountIdsLeavingDuringStart = [];
    private readonly List<RoomInvitation> _invitations = [];
    private DateTime? _unchangedSince;
    private int _reviewedVersion;

    public WaitingRoom(RoomIdentity identity, RoomSettings settings, RoomMember host)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(host);

        Identity = identity;
        Settings = settings;
        HostAccountId = host.AccountId;
        host.TakeSeat(FirstSeatIndex);
        host.SetReady(isReady: true);
        _members.Add(host);
    }

    public RoomIdentity Identity { get; }

    public RoomSettings Settings { get; private set; }

    public int HostAccountId { get; private set; }

    public int Version { get; private set; }

    public bool IsStarting { get; private set; }

    public IReadOnlyList<RoomMember> Members => _members;

    public IReadOnlyList<RoomInvitation> Invitations => _invitations;

    public bool IsHost(int accountId)
    {
        return accountId == HostAccountId;
    }

    public bool IsHostNamed(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        RoomMember host = _members.First(member => IsHost(member.AccountId));
        return host.Nickname == nickname;
    }

    public bool IsFull()
    {
        return CountTakenSeats() >= GetSeatCount();
    }

    public bool HasKicked(int accountId)
    {
        return _kickedAccountIds.Contains(accountId);
    }

    public bool IsReadyToStart()
    {
        return _members.Count == GetSeatCount() && _members.All(member => member.IsReady && !member.IsAway);
    }

    public void BeginStart()
    {
        if (!IsReadyToStart() || IsStarting)
        {
            throw new InvalidOperationException("The match of this room cannot start now.");
        }

        IsStarting = true;
    }

    public void LeaveDuringStart(int accountId)
    {
        _accountIdsLeavingDuringStart.Add(accountId);
    }

    public IReadOnlyList<int> CancelStart()
    {
        List<int> leavingAccountIds = [.. _accountIdsLeavingDuringStart];
        _accountIdsLeavingDuringStart.Clear();
        IsStarting = false;
        return leavingAccountIds;
    }

    public bool CanSeatAllMembers(RoomSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return CountTakenSeats() <= settings.GameMode.PlayerCount;
    }

    public void MarkDisconnected(int accountId, DateTime disconnectedAt)
    {
        RoomMember member = GetMember(accountId);
        member.GoAway(disconnectedAt);
        Version++;
    }

    public bool IsAway(int accountId)
    {
        RoomMember member = GetMember(accountId);
        return member.IsAway;
    }

    public void MarkReconnected(int accountId)
    {
        RoomMember member = GetMember(accountId);
        member.ComeBack();
        Version++;
    }

    public IReadOnlyList<RoomMember> ListLostMembers(DateTime now)
    {
        return _members.FindAll(member => member.HasUsedUpGrace(now));
    }

    public void NoteChanges(DateTime now)
    {
        if (_unchangedSince is null || _reviewedVersion != Version)
        {
            _unchangedSince = now;
            _reviewedVersion = Version;
        }
    }

    public bool IsIdle(DateTime now)
    {
        return _unchangedSince + RoomPolicy.IdleLimit <= now;
    }

    public bool HasInvited(int accountId)
    {
        return _invitations.Exists(invitation => invitation.Invitee.AccountId == accountId);
    }

    public Lookup<RoomInvitation> FindInvitation(int accountId)
    {
        RoomInvitation? invitation = _invitations.Find(candidate => candidate.Invitee.AccountId == accountId);
        return Lookup.FromNullable(invitation, $"InviteeAccountId={accountId}");
    }

    public void Invite(RoomInvitation invitation)
    {
        ArgumentNullException.ThrowIfNull(invitation);
        int inviteeAccountId = invitation.Invitee.AccountId;
        if (IsFull() || HasMember(inviteeAccountId) || HasInvited(inviteeAccountId))
        {
            throw new InvalidOperationException("The player cannot be invited to this room.");
        }

        _invitations.Add(invitation);
        Version++;
    }

    public void AdmitInvitee(int accountId)
    {
        RoomInvitation invitation = GetInvitation(accountId);
        _invitations.Remove(invitation);
        _kickedAccountIds.Remove(accountId);
        RoomMember invitee = invitation.Invitee;
        invitee.TakeSeat(FindFirstFreeSeat());
        invitee.SetReady(isReady: false);
        _members.Add(invitee);
        _members.Sort(CompareSeats);
        Version++;
    }

    public void WithdrawInvitation(int accountId)
    {
        RoomInvitation invitation = GetInvitation(accountId);
        _invitations.Remove(invitation);
        Version++;
    }

    public IReadOnlyList<RoomInvitation> RemoveExpiredInvitations(DateTime now)
    {
        List<RoomInvitation> expiredInvitations = _invitations.FindAll(invitation => invitation.IsExpiredAt(now));
        _invitations.RemoveAll(invitation => invitation.IsExpiredAt(now));
        Version += expiredInvitations.Count;
        return expiredInvitations;
    }

    public void Admit(RoomMember member)
    {
        ArgumentNullException.ThrowIfNull(member);
        if (IsFull() || HasKicked(member.AccountId) || HasMember(member.AccountId))
        {
            throw new InvalidOperationException("The player cannot take a seat in this room.");
        }

        member.TakeSeat(FindFirstFreeSeat());
        member.SetReady(isReady: false);
        _members.Add(member);
        _members.Sort(CompareSeats);
        Version++;
    }

    public void SetReady(int accountId, bool isReady)
    {
        if (IsHost(accountId))
        {
            return;
        }

        RoomMember member = GetMember(accountId);
        member.SetReady(isReady);
        Version++;
    }

    public void ChangeSettings(RoomSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!CanSeatAllMembers(settings))
        {
            throw new InvalidOperationException("The new game mode has fewer seats than members in the room.");
        }

        Settings = settings;
        Version++;
        for (int memberIndex = 0; memberIndex < _members.Count; memberIndex++)
        {
            RoomMember member = _members[memberIndex];
            member.TakeSeat(FirstSeatIndex + memberIndex);
            member.SetReady(IsHost(member.AccountId));
        }
    }

    public Lookup<RoomMember> FindMember(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        RoomMember? member = _members.FirstOrDefault(candidate => candidate.Nickname == nickname);
        if (member is null)
        {
            return Lookup.Missing<RoomMember>($"Nickname={nickname}");
        }

        return Lookup.Found(member);
    }

    public Lookup<int> FindDepartedAccountId(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        bool isDepartedPlayer = _departedAccountIdsByNickname.TryGetValue(nickname, out int accountId);
        if (!isDepartedPlayer)
        {
            return Lookup.Missing<int>($"DepartedNickname={nickname}");
        }

        return Lookup.Found(accountId);
    }

    public void Kick(int accountId)
    {
        if (IsHost(accountId))
        {
            throw new InvalidOperationException("The host cannot be kicked from their own room.");
        }

        _kickedAccountIds.Add(accountId);
        Version++;
        RoomMember? member = _members.FirstOrDefault(candidate => candidate.AccountId == accountId);
        if (member is not null)
        {
            _members.Remove(member);
        }
    }

    public void PassHostToNextMember()
    {
        if (_members.Count <= 1)
        {
            throw new InvalidOperationException("The host is alone in the room and closes it instead.");
        }

        RoomMember departingHost = GetMember(HostAccountId);
        _members.Remove(departingHost);
        _departedAccountIdsByNickname[departingHost.Nickname] = departingHost.AccountId;
        RoomMember nextHost = FindNextHost();
        HostAccountId = nextHost.AccountId;
        nextHost.SetReady(isReady: true);
        _invitations.Clear();
        Version++;
    }

    public void Remove(int accountId)
    {
        if (IsHost(accountId))
        {
            throw new InvalidOperationException("The host closes the room instead of leaving it.");
        }

        RoomMember departingMember = GetMember(accountId);
        _members.Remove(departingMember);
        _departedAccountIdsByNickname[departingMember.Nickname] = departingMember.AccountId;
        Version++;
    }

    private int GetSeatCount()
    {
        return Settings.GameMode.PlayerCount;
    }

    private int CountTakenSeats()
    {
        return _members.Count + _invitations.Count;
    }

    private RoomInvitation GetInvitation(int accountId)
    {
        return _invitations.Find(candidate => candidate.Invitee.AccountId == accountId)
            ?? throw new InvalidOperationException("The player has no pending invitation to this room.");
    }

    private bool HasMember(int accountId)
    {
        return _members.Any(member => member.AccountId == accountId);
    }

    private RoomMember FindNextHost()
    {
        List<RoomMember> registeredMembers = _members.FindAll(
            member => !GuestPolicy.IsGuestNickname(member.Nickname));
        List<RoomMember> candidates = registeredMembers.Count > 0 ? registeredMembers : _members;
        RoomMember nextHost = candidates.Find(member => !member.IsAway) ?? candidates[FirstSeatIndex];
        return nextHost;
    }

    private int FindFirstFreeSeat()
    {
        int seatIndex = FirstSeatIndex;
        while (_members.Any(member => member.SeatIndex == seatIndex))
        {
            seatIndex++;
        }

        return seatIndex;
    }

    private static int CompareSeats(RoomMember first, RoomMember second)
    {
        return first.SeatIndex.CompareTo(second.SeatIndex);
    }

    private RoomMember GetMember(int accountId)
    {
        return _members.FirstOrDefault(candidate => candidate.AccountId == accountId)
            ?? throw new InvalidOperationException("The player is not a member of this room.");
    }
}
