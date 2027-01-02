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
    private readonly IMatchmakingNotifier _matchmakingNotifier;
    private readonly IMatchRepository _matchRepository;
    private readonly IPlayingDevice _playingDevice;

    public MatchSearchService(
        ISessionVerifier sessionVerifier,
        IMatchmakingPlayerVerifier playerVerifier,
        IMatchmakingPool matchmakingPool,
        IMatchmakingNotifier matchmakingNotifier,
        IMatchRepository matchRepository,
        IPlayingDevice playingDevice)
    {
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(playerVerifier);
        ArgumentNullException.ThrowIfNull(matchmakingPool);
        ArgumentNullException.ThrowIfNull(matchmakingNotifier);
        ArgumentNullException.ThrowIfNull(matchRepository);
        ArgumentNullException.ThrowIfNull(playingDevice);

        _sessionVerifier = sessionVerifier;
        _playerVerifier = playerVerifier;
        _matchmakingPool = matchmakingPool;
        _matchmakingNotifier = matchmakingNotifier;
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
        _matchmakingPool.TryAdd(matchSearch);
    }

    /// <inheritdoc/>
    public void CancelSearch(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = _sessionVerifier.Verify(sessionToken, now);
        if (!_matchmakingPool.TryRemove(player.AccountId))
        {
            return;
        }

        _matchmakingNotifier.NotifySearchEnded(player.AccountId, SearchEndReason.Cancelled);
    }

    /// <inheritdoc/>
    public void ConfirmPresence(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = _sessionVerifier.Verify(sessionToken, now);
        _matchmakingPool.ConfirmPresence(player.AccountId, now);
    }
}
