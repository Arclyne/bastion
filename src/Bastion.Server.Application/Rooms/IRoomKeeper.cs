using System;
using Bastion.Domain.Common;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Rooms;

public interface IRoomKeeper
{
    RoomSnapshot Open(ConnectedPlayer host, RoomSettings settings, DateTime now);

    RoomSnapshot Join(ConnectedPlayer player, string code, DateTime now);

    RoomSnapshot SetReady(int accountId, bool isReady);

    RoomSnapshot ChangeSettings(int accountId, RoomSettings settings, DateTime now);

    RoomSnapshot Kick(int hostAccountId, string nickname);

    int StartMatch(int hostAccountId, DateTime now);

    void Leave(int accountId, DateTime now);

    void MarkDisconnected(int accountId, DateTime now);

    Lookup<RoomSnapshot> ReturnToRoom(int accountId);

    void LeaveAfterLogout(int accountId, DateTime now);

    void RemoveLostMembers(DateTime now);

    void CloseIdleRooms(DateTime now);

    Lookup<RoomSnapshot> FindRoomOf(int accountId);

    int CloseRoomsLeftOpen(DateTime now);

    RoomSnapshot Invite(int hostAccountId, RoomMember invitee, DateTime now);

    RoomSnapshot JoinInvited(string hostNickname, int inviteeAccountId, DateTime now);

    void DeclineInvitation(string hostNickname, int inviteeAccountId);

    void ExpireInvitations(DateTime now);

    void EndInvitationsTo(int inviteeAccountId);
}
