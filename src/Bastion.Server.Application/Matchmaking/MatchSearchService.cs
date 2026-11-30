using System;
using Bastion.Domain.Common;
using Bastion.Domain.Matchmaking;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Matchmaking;

/// <inheritdoc/>
public sealed class MatchSearchService : IMatchSearchService
{
    private readonly IMatchmakingPlayerVerifier _playerVerifier;
    private readonly IMatchmakingQueue _matchmakingQueue;
    private readonly IMatchmakingNotifier _matchmakingNotifier;
    private readonly IMatchRepository _matchRepository;

    public MatchSearchService(
        IMatchmakingPlayerVerifier playerVerifier,
        IMatchmakingQueue matchmakingQueue,
        IMatchmakingNotifier matchmakingNotifier,
        IMatchRepository matchRepository)
    {
        ArgumentNullException.ThrowIfNull(playerVerifier);
        ArgumentNullException.ThrowIfNull(matchmakingQueue);
        ArgumentNullException.ThrowIfNull(matchmakingNotifier);
        ArgumentNullException.ThrowIfNull(matchRepository);

        _playerVerifier = playerVerifier;
        _matchmakingQueue = matchmakingQueue;
        _matchmakingNotifier = matchmakingNotifier;
        _matchRepository = matchRepository;
    }

    /// <inheritdoc/>
    public void StartSearch(string sessionToken, SearchChoice choice, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(choice);

        ConnectedPlayer player = _playerVerifier.VerifyPlayerCanSearch(sessionToken, choice, now);
        Lookup<short> foundEloRating = _matchRepository.FindEloRating(player.AccountId, choice.GameModeCode);
        short eloRating = foundEloRating.IsFound ? foundEloRating.GetValue() : ModeStatistic.DefaultEloRating;
        var matchSearch = new MatchSearch(player.AccountId, player.Nickname, eloRating, choice, now);
        _matchmakingQueue.TryAdd(matchSearch);
    }

    /// <inheritdoc/>
    public void CancelSearch(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = _playerVerifier.VerifySession(sessionToken, now);
        if (!_matchmakingQueue.TryRemove(player.AccountId))
        {
            return;
        }

        _matchmakingNotifier.NotifySearchEnded(player.AccountId, SearchEndReason.Cancelled);
    }

    /// <inheritdoc/>
    public void ConfirmPresence(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = _playerVerifier.VerifySession(sessionToken, now);
        _matchmakingQueue.ConfirmPresence(player.AccountId, now);
    }
}
