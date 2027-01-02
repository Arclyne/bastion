using System;
using System.Collections.Generic;
using Bastion.Domain.Common;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Rooms.Invitations;

namespace Bastion.Server.Application.Rooms;

public interface IRoomRegistry
{
    bool IsInRoom(int accountId);

    string CreateUnusedCode();

    bool TryOpen(WaitingRoom room);

    RoomSnapshot Admit(string code, RoomMember member, DateTime now);

    void ForgiveFailedCode(int accountId, DateTime attemptedAt);

    bool HasUsedUpCodeAttempts(int accountId, DateTime now);

    RoomSnapshot SetReady(int accountId, bool isReady);

    RoomSnapshot FindHostedRoom(int accountId);

    RoomSnapshot ChangeSettings(int accountId, RoomSettings settings);

    RoomKick Kick(int hostAccountId, string nickname);

    Lookup<RoomDeparture> Leave(int accountId);

    Lookup<RoomSnapshot> MarkDisconnected(int accountId, DateTime disconnectedAt);

    Lookup<RoomSnapshot> MarkReconnected(int accountId);

    IReadOnlyList<RoomDeparture> RemoveLostMembers(DateTime now);

    IReadOnlyList<RoomSnapshot> RemoveIdleRooms(DateTime now);

    Lookup<RoomSnapshot> FindRoomOf(int accountId);

    RoomSnapshot BeginStart(int hostAccountId);

    void CompleteStart(string code);

    IReadOnlyList<int> CancelStart(string code);

    RoomSnapshot Invite(int hostAccountId, RoomInvitation invitation, DateTime now);

    EndedInvitation AdmitInvitee(string hostNickname, int inviteeAccountId, DateTime now);

    EndedInvitation DeclineInvitation(string hostNickname, int inviteeAccountId);

    IReadOnlyList<EndedInvitation> RemoveExpiredInvitations(DateTime now);

    IReadOnlyList<EndedInvitation> RemoveInvitationsTo(int inviteeAccountId);
}
