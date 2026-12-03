using System;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Rooms;

public sealed class RoomPlayerVerifier : IRoomPlayerVerifier
{
    private readonly ISessionVerifier _sessionVerifier;
    private readonly IMatchRepository _matchRepository;
    private readonly IMatchmakingNotifier _matchmakingNotifier;
    private readonly IMatchmakingQueue _matchmakingQueue;
    private readonly IRoomRegistry _roomRegistry;

    public RoomPlayerVerifier(
        ISessionVerifier sessionVerifier,
        IMatchRepository matchRepository,
        IMatchmakingNotifier matchmakingNotifier,
        IMatchmakingQueue matchmakingQueue,
        IRoomRegistry roomRegistry)
    {
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(matchRepository);
        ArgumentNullException.ThrowIfNull(matchmakingNotifier);
        ArgumentNullException.ThrowIfNull(matchmakingQueue);
        ArgumentNullException.ThrowIfNull(roomRegistry);

        _sessionVerifier = sessionVerifier;
        _matchRepository = matchRepository;
        _matchmakingNotifier = matchmakingNotifier;
        _matchmakingQueue = matchmakingQueue;
        _roomRegistry = roomRegistry;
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
        if (!_matchmakingNotifier.HasNotificationChannel(accountId))
        {
            throw new RoomInvitationRejectedException(RoomInvitationRejection.FriendOffline);
        }

        if (_roomRegistry.IsInRoom(accountId))
        {
            throw new RoomInvitationRejectedException(RoomInvitationRejection.FriendInRoom);
        }

        if (_matchmakingQueue.IsSearching(accountId))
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
        if (!_matchmakingNotifier.HasNotificationChannel(accountId))
        {
            throw new RoomRejectedException(RoomRejection.NotificationsUnavailable);
        }

        if (_roomRegistry.IsInRoom(accountId))
        {
            throw new RoomRejectedException(RoomRejection.InRoom);
        }

        if (_matchmakingQueue.IsSearching(accountId))
        {
            throw new RoomRejectedException(RoomRejection.SearchingMatch);
        }

        if (_matchRepository.HasUnfinishedParticipation(accountId))
        {
            throw new RoomRejectedException(RoomRejection.UnfinishedMatch);
        }
    }
}
