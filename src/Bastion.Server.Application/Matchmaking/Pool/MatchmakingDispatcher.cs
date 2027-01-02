using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Bastion.Domain.Matchmaking;
using Bastion.Server.Application.Matchmaking.Creation;

namespace Bastion.Server.Application.Matchmaking.Pool;

public sealed class MatchmakingDispatcher : IMatchmakingDispatcher
{
    private readonly IMatchmakingPool _matchmakingPool;
    private readonly IMatchmakingNotifier _matchmakingNotifier;
    private readonly IRankedMatchCreator _rankedMatchCreator;

    public MatchmakingDispatcher(
        IMatchmakingPool matchmakingPool,
        IMatchmakingNotifier matchmakingNotifier,
        IRankedMatchCreator rankedMatchCreator)
    {
        ArgumentNullException.ThrowIfNull(matchmakingPool);
        ArgumentNullException.ThrowIfNull(matchmakingNotifier);
        ArgumentNullException.ThrowIfNull(rankedMatchCreator);

        _matchmakingPool = matchmakingPool;
        _matchmakingNotifier = matchmakingNotifier;
        _rankedMatchCreator = rankedMatchCreator;
    }

    public void ReviewAndNotify(DateTime now)
    {
        PoolReview review = _matchmakingPool.Review(now);
        Task[] creations = StartCreations(review.Pairings, now);
        foreach (MatchSearch matchSearch in review.ExpiredSearches)
        {
            _matchmakingNotifier.NotifySearchEnded(matchSearch.AccountId, SearchEndReason.PresenceExpired);
        }

        foreach (MatchSearch matchSearch in review.UnpairableSearches)
        {
            _matchmakingNotifier.NotifySearchEnded(matchSearch.AccountId, SearchEndReason.MatchCreationFailed);
        }

        foreach (PresenceRequest request in review.PresenceRequests)
        {
            _matchmakingNotifier.NotifyPresenceRequested(request);
        }

        Task.WaitAll(creations);
    }

    private Task[] StartCreations(IReadOnlyList<MatchPairing> pairings, DateTime now)
    {
        var creations = new List<Task>();
        foreach (MatchPairing pairing in pairings)
        {
            Action createMatch = () => _rankedMatchCreator.CreateMatch(pairing, now);
            creations.Add(Task.Run(createMatch));
        }

        return [.. creations];
    }
}
