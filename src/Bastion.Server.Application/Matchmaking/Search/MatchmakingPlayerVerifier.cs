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
        RequireConnection(session);
        RequireNoUnfinishedMatch(player.AccountId);
        RequireNoRoom(player.AccountId);
        return player;
    }

    public void VerifyPlayerCanKeepSearching(PlayerSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        RequireConnection(session);
        RequireNoUnfinishedMatch(session.AccountId);
        RequireNoRoom(session.AccountId);
    }

    private void RequireConnection(PlayerSession session)
    {
        if (!_playingDevice.IsConnected(session))
        {
            throw new SearchRejectedException(SearchRejection.NotificationsUnavailable);
        }
    }

    private void RequireNoUnfinishedMatch(int accountId)
    {
        if (_matchRepository.HasUnfinishedParticipation(accountId))
        {
            throw new SearchRejectedException(SearchRejection.UnfinishedMatch);
        }
    }

    private void RequireNoRoom(int accountId)
    {
        if (_roomRegistry.IsInRoom(accountId))
        {
            throw new SearchRejectedException(SearchRejection.InRoom);
        }
    }
}
