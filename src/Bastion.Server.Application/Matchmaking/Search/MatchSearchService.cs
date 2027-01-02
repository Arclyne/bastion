using System;
using Bastion.Domain.Common;
using Bastion.Domain.Matchmaking;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Matchmaking.Search;

/// <inheritdoc/>
public sealed class MatchSearchService : IMatchSearchService
{
    private readonly ISessionVerifier _sessionVerifier;
    private readonly IMatchmakingPlayerVerifier _playerVerifier;
    private readonly IMatchmakingPool _matchmakingPool;
    private readonly IMatchRepository _matchRepository;
    private readonly IPlayingDevice _playingDevice;

    public MatchSearchService(
        ISessionVerifier sessionVerifier,
        IMatchmakingPlayerVerifier playerVerifier,
        IMatchmakingPool matchmakingPool,
        IMatchRepository matchRepository,
        IPlayingDevice playingDevice)
    {
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(playerVerifier);
        ArgumentNullException.ThrowIfNull(matchmakingPool);
        ArgumentNullException.ThrowIfNull(matchRepository);
        ArgumentNullException.ThrowIfNull(playingDevice);

        _sessionVerifier = sessionVerifier;
        _playerVerifier = playerVerifier;
        _matchmakingPool = matchmakingPool;
        _matchRepository = matchRepository;
        _playingDevice = playingDevice;
    }

    /// <inheritdoc/>
    public void StartSearch(string sessionToken, SearchChoice choice, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(choice);

        ConnectedPlayer player = _playerVerifier.VerifyPlayerCanSearch(sessionToken, choice, now);
        Lookup<short> foundEloRating = _matchRepository.FindEloRating(player.AccountId, choice.GameModeCode);
        short eloRating = foundEloRating.IsFound ? foundEloRating.GetValue() : ModeStatistic.DefaultEloRating;
        var matchSearch = new MatchSearch(player.AccountId, player.Nickname, eloRating, choice, now)
        {
            Avatar = player.Avatar,
        };
        PlayerSession session = _sessionVerifier.VerifySession(sessionToken, now);
        _playingDevice.MoveTo(session);
        _matchmakingPool.Place(matchSearch);
        WithdrawIfNoLongerPossible(session);
    }

    /// <inheritdoc/>
    public void CancelSearch(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        PlayerSession session = _sessionVerifier.VerifySession(sessionToken, now);
        if (_playingDevice.IsPlaying(session))
        {
            _matchmakingPool.TryRemove(session.AccountId);
        }
    }

    /// <inheritdoc/>
    public void ConfirmPresence(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        PlayerSession session = _sessionVerifier.VerifySession(sessionToken, now);
        if (_playingDevice.IsPlaying(session))
        {
            _matchmakingPool.ConfirmPresence(session.AccountId, now);
        }
    }

    private void WithdrawIfNoLongerPossible(PlayerSession session)
    {
        bool canKeepSearching = false;
        try
        {
            _playerVerifier.VerifyPlayerCanKeepSearching(session);
            canKeepSearching = true;
        }
        finally
        {
            if (!canKeepSearching)
            {
                _matchmakingPool.TryRemove(session.AccountId);
            }
        }
    }
}
