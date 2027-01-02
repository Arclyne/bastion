using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Rooms.Invitations;

namespace Bastion.Server.Application.Rooms;

public sealed record RoomSnapshot
{
    private RoomSnapshot(RoomIdentity identity, RoomSettings settings, IReadOnlyList<RoomMemberSnapshot> members)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(members);

        Identity = identity;
        Settings = settings;
        Members = members;
    }

    public RoomIdentity Identity { get; }

    public RoomSettings Settings { get; }

    public IReadOnlyList<RoomMemberSnapshot> Members { get; }

    public IReadOnlyList<InvitationSnapshot> Invitations { get; private init; } = [];

    public int Version { get; private init; }

    public static RoomSnapshot Capture(WaitingRoom room)
    {
        ArgumentNullException.ThrowIfNull(room);

        IEnumerable<RoomMemberSnapshot> capturedMembers = room.Members.Select(member => CaptureMember(room, member));
        List<RoomMemberSnapshot> members = [.. capturedMembers];
        IEnumerable<InvitationSnapshot> capturedInvitations = room.Invitations.Select(InvitationSnapshot.Capture);
        return new RoomSnapshot(room.Identity, room.Settings, members)
        {
            Invitations = [.. capturedInvitations],
            Version = room.Version,
        };
    }

    public int GetSeatCount()
    {
        return Settings.GameMode.PlayerCount;
    }

    public bool CanSeatAllMembers(RoomSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        int takenSeatCount = Members.Count + Invitations.Count;
        return takenSeatCount <= settings.GameMode.PlayerCount;
    }

    public RoomMemberSnapshot GetHost()
    {
        return Members.First(member => member.IsHost);
    }

    public InvitationSnapshot GetInvitation(int inviteeAccountId)
    {
        return Invitations.First(invitation => invitation.AccountId == inviteeAccountId);
    }

    public IReadOnlyList<int> ListAccountIdsExcept(int excludedAccountId)
    {
        IEnumerable<int> accountIds = Members
            .Select(member => member.AccountId)
            .Where(accountId => accountId != excludedAccountId);
        return [.. accountIds];
    }

    private static RoomMemberSnapshot CaptureMember(WaitingRoom room, RoomMember member)
    {
        bool isHost = room.IsHost(member.AccountId);
        return new RoomMemberSnapshot
        {
            AccountId = member.AccountId,
            Nickname = member.Nickname,
            SeatIndex = member.SeatIndex,
            IsReady = member.IsReady,
            IsHost = isHost,
            Avatar = member.Avatar,
        };
    }
}
