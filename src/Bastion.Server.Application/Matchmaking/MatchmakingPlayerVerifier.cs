using System;
using Bastion.Domain.Matchmaking;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Matchmaking;

public sealed class MatchmakingPlayerVerifier : IMatchmakingPlayerVerifier
{
    private readonly ISessionVerifier _sessionVerifier;
    private readonly IMatchRepository _matchRepository;
    private readonly IMatchmakingNotifier _matchmakingNotifier;
    private readonly IRoomRegistry _roomRegistry;

    public MatchmakingPlayerVerifier(
        ISessionVerifier sessionVerifier,
        IMatchRepository matchRepository,
        IMatchmakingNotifier matchmakingNotifier,
        IRoomRegistry roomRegistry)
    {
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(matchRepository);
        ArgumentNullException.ThrowIfNull(matchmakingNotifier);
        ArgumentNullException.ThrowIfNull(roomRegistry);

        _sessionVerifier = sessionVerifier;
        _matchRepository = matchRepository;
        _matchmakingNotifier = matchmakingNotifier;
        _roomRegistry = roomRegistry;
    }

    public ConnectedPlayer VerifySession(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        return _sessionVerifier.Verify(sessionToken, now);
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

        if (!_matchmakingNotifier.HasNotificationChannel(player.AccountId))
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
