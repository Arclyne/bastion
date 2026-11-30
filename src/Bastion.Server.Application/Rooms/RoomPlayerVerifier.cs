using System;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Rooms;

public sealed class RoomPlayerVerifier : IRoomPlayerVerifier
{
    private readonly ISessionVerifier _sessionVerifier;
    private readonly IMatchRepository _matchRepository;
    private readonly IPlayerActivity _playerActivity;

    public RoomPlayerVerifier(ISessionVerifier sessionVerifier, IMatchRepository matchRepository, IPlayerActivity playerActivity)
    {
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(matchRepository);
        ArgumentNullException.ThrowIfNull(playerActivity);

        _sessionVerifier = sessionVerifier;
        _matchRepository = matchRepository;
        _playerActivity = playerActivity;
    }

    public ConnectedPlayer VerifySession(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        return _sessionVerifier.Verify(sessionToken, now);
    }

    public ConnectedPlayer VerifyPlayerCanEnterRoom(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = VerifySession(sessionToken, now);
        VerifyAccountCanEnterRoom(player.AccountId);
        return player;
    }

    public ConnectedPlayer VerifyRegisteredPlayerCanEnterRoom(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(sessionToken, now);
        VerifyAccountCanEnterRoom(player.AccountId);
        return player;
    }

    public void VerifyPlayerCanBeInvited(int accountId)
    {
        if (!_playerActivity.HasNotificationChannel(accountId))
        {
            throw new RoomInvitationRejectedException(RoomInvitationRejection.FriendOffline);
        }

        if (_playerActivity.IsInRoom(accountId))
        {
            throw new RoomInvitationRejectedException(RoomInvitationRejection.FriendInRoom);
        }

        if (_playerActivity.IsSearchingMatch(accountId))
        {
            throw new RoomInvitationRejectedException(RoomInvitationRejection.FriendSearchingMatch);
        }

        if (_matchRepository.HasUnfinishedParticipation(accountId))
        {
            throw new RoomInvitationRejectedException(RoomInvitationRejection.FriendInMatch);
        }
    }

    private void VerifyAccountCanEnterRoom(int accountId)
    {
        if (!_playerActivity.HasNotificationChannel(accountId))
        {
            throw new RoomRejectedException(RoomRejection.NotificationsUnavailable);
        }

        if (_playerActivity.IsInRoom(accountId))
        {
            throw new RoomRejectedException(RoomRejection.InRoom);
        }

        if (_playerActivity.IsSearchingMatch(accountId))
        {
            throw new RoomRejectedException(RoomRejection.SearchingMatch);
        }

        if (_matchRepository.HasUnfinishedParticipation(accountId))
        {
            throw new RoomRejectedException(RoomRejection.UnfinishedMatch);
        }
    }
}
