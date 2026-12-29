using System;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Application.Rooms.Invitations;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Rooms;

public sealed class RoomPlayerVerifier : IRoomPlayerVerifier
{
    private readonly ISessionVerifier _sessionVerifier;
    private readonly IMatchRepository _matchRepository;
    private readonly IMatchmakingNotifier _matchmakingNotifier;
    private readonly IMatchmakingPool _matchmakingPool;
    private readonly IRoomRegistry _roomRegistry;
    private readonly IPlayingDevice _playingDevice;

    public RoomPlayerVerifier(
        ISessionVerifier sessionVerifier,
        IMatchRepository matchRepository,
        IMatchmakingNotifier matchmakingNotifier,
        IMatchmakingPool matchmakingPool,
        IRoomRegistry roomRegistry,
        IPlayingDevice playingDevice)
    {
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(matchRepository);
        ArgumentNullException.ThrowIfNull(matchmakingNotifier);
        ArgumentNullException.ThrowIfNull(matchmakingPool);
        ArgumentNullException.ThrowIfNull(roomRegistry);
        ArgumentNullException.ThrowIfNull(playingDevice);

        _sessionVerifier = sessionVerifier;
        _matchRepository = matchRepository;
        _matchmakingNotifier = matchmakingNotifier;
        _matchmakingPool = matchmakingPool;
        _roomRegistry = roomRegistry;
        _playingDevice = playingDevice;
    }

    public ConnectedPlayer VerifyPlayerCanEnterRoom(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = _sessionVerifier.Verify(sessionToken, now);
        VerifySessionCanEnterRoom(sessionToken, now);
        return player;
    }

    public ConnectedPlayer VerifyRegisteredPlayerCanEnterRoom(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(sessionToken, now);
        VerifySessionCanEnterRoom(sessionToken, now);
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

        if (_matchmakingPool.IsSearching(accountId))
        {
            throw new RoomInvitationRejectedException(RoomInvitationRejection.FriendSearchingMatch);
        }

        if (_matchRepository.HasUnfinishedParticipation(accountId))
        {
            throw new RoomInvitationRejectedException(RoomInvitationRejection.FriendInMatch);
        }
    }

    private void VerifySessionCanEnterRoom(string sessionToken, DateTime now)
    {
        PlayerSession session = _sessionVerifier.VerifySession(sessionToken, now);
        int accountId = session.AccountId;
        if (!_playingDevice.IsConnected(session))
        {
            throw new RoomRejectedException(RoomRejection.NotificationsUnavailable);
        }

        if (_roomRegistry.IsInRoom(accountId))
        {
            throw new RoomRejectedException(RoomRejection.InRoom);
        }

        if (_matchmakingPool.IsSearching(accountId))
        {
            throw new RoomRejectedException(RoomRejection.SearchingMatch);
        }

        if (_matchRepository.HasUnfinishedParticipation(accountId))
        {
            throw new RoomRejectedException(RoomRejection.UnfinishedMatch);
        }
    }
}
