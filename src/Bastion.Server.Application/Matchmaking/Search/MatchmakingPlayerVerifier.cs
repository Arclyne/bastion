using System;
using Bastion.Domain.Matchmaking;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Matchmaking.Search;

public sealed class MatchmakingPlayerVerifier : IMatchmakingPlayerVerifier
{
    private readonly ISessionVerifier _sessionVerifier;
    private readonly IMatchRepository _matchRepository;
    private readonly IPlayingDevice _playingDevice;
    private readonly IRoomRegistry _roomRegistry;

    public MatchmakingPlayerVerifier(
        ISessionVerifier sessionVerifier,
        IMatchRepository matchRepository,
        IPlayingDevice playingDevice,
        IRoomRegistry roomRegistry)
    {
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(matchRepository);
        ArgumentNullException.ThrowIfNull(playingDevice);
        ArgumentNullException.ThrowIfNull(roomRegistry);

        _sessionVerifier = sessionVerifier;
        _matchRepository = matchRepository;
        _playingDevice = playingDevice;
        _roomRegistry = roomRegistry;
    }

    public ConnectedPlayer VerifyPlayerCanSearch(string sessionToken, SearchChoice choice, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(choice);

        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(sessionToken, now);
        if (!choice.IsValid())
        {
            throw new SearchRejectedException(SearchRejection.InvalidChoice);
        }

        PlayerSession session = _sessionVerifier.VerifySession(sessionToken, now);
        if (!_playingDevice.IsConnected(session))
        {
            throw new SearchRejectedException(SearchRejection.NotificationsUnavailable);
        }

        if (_matchRepository.HasUnfinishedParticipation(player.AccountId))
        {
            throw new SearchRejectedException(SearchRejection.UnfinishedMatch);
        }

        if (_roomRegistry.IsInRoom(player.AccountId))
        {
            throw new SearchRejectedException(SearchRejection.InRoom);
        }

        return player;
    }
}
