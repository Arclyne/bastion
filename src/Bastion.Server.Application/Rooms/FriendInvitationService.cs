using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Rooms;

/// <inheritdoc/>
public sealed class FriendInvitationService : IFriendInvitationService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionVerifier _sessionVerifier;
    private readonly RoomInvitationDesk _desk;

    public FriendInvitationService(IUnitOfWork unitOfWork, ISessionVerifier sessionVerifier, RoomInvitationDesk desk)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(desk);

        _unitOfWork = unitOfWork;
        _sessionVerifier = sessionVerifier;
        _desk = desk;
    }

    /// <inheritdoc/>
    public RoomSnapshot InviteFriend(string sessionToken, RequestedInvitation invitation, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(invitation);

        PlayerIdentity inviter = _sessionVerifier.VerifyRegisteredIdentity(sessionToken, now);
        RoomSettings settings = _desk.SettingsValidator.Validate(invitation.RequestedSettings);
        PlayerIdentity friend = FindFriend(inviter.AccountId, invitation.FriendCode);
        _desk.PlayerVerifier.VerifyPlayerCanBeInvited(friend.AccountId);
        Lookup<RoomSnapshot> foundRoom = _desk.RoomKeeper.FindRoomOf(inviter.AccountId);
        if (!foundRoom.IsFound)
        {
            ConnectedPlayer host = _desk.PlayerVerifier.VerifyPlayerCanEnterRoom(sessionToken, now);
            _desk.RoomKeeper.Open(host, settings, now);
        }

        var invitee = new RoomMember(friend.AccountId, friend.Nickname);
        return _desk.RoomKeeper.Invite(inviter.AccountId, invitee, now);
    }

    /// <inheritdoc/>
    public RoomSnapshot AcceptInvitation(string sessionToken, string hostNickname, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(hostNickname);

        ConnectedPlayer invitee = _desk.PlayerVerifier.VerifyRegisteredPlayerCanEnterRoom(sessionToken, now);
        return _desk.RoomKeeper.JoinInvited(hostNickname, invitee.AccountId, now);
    }

    /// <inheritdoc/>
    public void DeclineInvitation(string sessionToken, string hostNickname, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(hostNickname);

        ConnectedPlayer invitee = _sessionVerifier.VerifyRegistered(sessionToken, now);
        _desk.RoomKeeper.DeclineInvitation(hostNickname, invitee.AccountId);
    }

    private PlayerIdentity FindFriend(int accountId, string friendCode)
    {
        Lookup<PlayerIdentity> foundPlayer = FriendCodeLookup.FindPlayer(_unitOfWork.Accounts, friendCode);
        if (!foundPlayer.IsFound)
        {
            throw new RoomInvitationRejectedException(RoomInvitationRejection.NotFriends);
        }

        PlayerIdentity player = foundPlayer.GetValue();
        IReadOnlyList<int> friendAccountIds = _unitOfWork.Friendships.ListFriendAccountIds(accountId);
        if (!friendAccountIds.Contains(player.AccountId))
        {
            throw new RoomInvitationRejectedException(RoomInvitationRejection.NotFriends);
        }

        return player;
    }
}
