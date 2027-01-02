using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.Profiles;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Friends.Search;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Rooms.Invitations;

/// <inheritdoc/>
public sealed class FriendInvitationService : IFriendInvitationService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionVerifier _sessionVerifier;
    private readonly IRoomPlayerVerifier _playerVerifier;
    private readonly IRoomSettingsValidator _settingsValidator;
    private readonly IRoomKeeper _roomKeeper;
    private readonly IPlayingDevice _playingDevice;

    public FriendInvitationService(
        IUnitOfWork unitOfWork,
        ISessionVerifier sessionVerifier,
        IRoomPlayerVerifier playerVerifier,
        IRoomSettingsValidator settingsValidator,
        IRoomKeeper roomKeeper,
        IPlayingDevice playingDevice)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(playerVerifier);
        ArgumentNullException.ThrowIfNull(settingsValidator);
        ArgumentNullException.ThrowIfNull(roomKeeper);
        ArgumentNullException.ThrowIfNull(playingDevice);

        _unitOfWork = unitOfWork;
        _sessionVerifier = sessionVerifier;
        _playerVerifier = playerVerifier;
        _settingsValidator = settingsValidator;
        _roomKeeper = roomKeeper;
        _playingDevice = playingDevice;
    }

    /// <inheritdoc/>
    public RoomSnapshot InviteFriend(string sessionToken, RequestedInvitation invitation, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(invitation);

        PlayerIdentity inviter = _sessionVerifier.VerifyRegisteredIdentity(sessionToken, now);
        RoomSettings settings = _settingsValidator.Validate(invitation.RequestedSettings);
        PlayerIdentity friend = FindFriend(inviter.AccountId, invitation.FriendCode);
        _playerVerifier.VerifyPlayerCanBeInvited(friend.AccountId);
        var invitee = new RoomMember(friend.AccountId, friend.Nickname)
        {
            Avatar = new ProfileAvatar(friend.IconId, friend.PhotoId),
        };
        Lookup<RoomSnapshot> foundRoom = _roomKeeper.FindRoomOf(inviter.AccountId);
        if (foundRoom.IsFound)
        {
            RoomSnapshot room = _roomKeeper.Invite(inviter.AccountId, invitee, now);
            PlayFromThisDevice(sessionToken, now);
            return room;
        }

        ConnectedPlayer host = _playerVerifier.VerifyPlayerCanEnterRoom(sessionToken, now);
        PlayFromThisDevice(sessionToken, now);
        _roomKeeper.Open(host, settings, now);
        return InviteToNewRoom(host.AccountId, invitee, now);
    }

    /// <inheritdoc/>
    public RoomSnapshot AcceptInvitation(string sessionToken, string hostNickname, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(hostNickname);

        ConnectedPlayer invitee = _playerVerifier.VerifyRegisteredPlayerCanEnterRoom(sessionToken, now);
        PlayFromThisDevice(sessionToken, now);
        return _roomKeeper.JoinInvited(hostNickname, invitee.AccountId, now);
    }

    /// <inheritdoc/>
    public void DeclineInvitation(string sessionToken, string hostNickname, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(hostNickname);

        ConnectedPlayer invitee = _sessionVerifier.VerifyRegistered(sessionToken, now);
        _roomKeeper.DeclineInvitation(hostNickname, invitee.AccountId);
    }

    private RoomSnapshot InviteToNewRoom(int hostAccountId, RoomMember invitee, DateTime now)
    {
        try
        {
            return _roomKeeper.Invite(hostAccountId, invitee, now);
        }
        catch (RoomInvitationRejectedException)
        {
            _roomKeeper.Leave(hostAccountId, now);
            throw;
        }
    }

    private void PlayFromThisDevice(string sessionToken, DateTime now)
    {
        PlayerSession session = _sessionVerifier.VerifySession(sessionToken, now);
        _playingDevice.MoveTo(session);
    }

    private PlayerIdentity FindFriend(int accountId, string friendCode)
    {
        Lookup<PlayerIdentity> foundPlayer = PlayerDirectory.FindByFriendCode(_unitOfWork.Accounts, friendCode);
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
