using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Bastion.Domain.Common;
using Bastion.Domain.Matchmaking;

namespace Bastion.Server.Application.Matchmaking.Pool;

public sealed class MatchmakingPool : IMatchmakingPool
{
    private readonly Lock _searchesLock = new();
    private readonly Dictionary<int, MatchSearch> _searches = [];

    public void Place(MatchSearch matchSearch)
    {
        ArgumentNullException.ThrowIfNull(matchSearch);

        lock (_searchesLock)
        {
            MatchSearch? currentSearch = _searches.GetValueOrDefault(matchSearch.AccountId);
            if (currentSearch is not null && currentSearch.Choice == matchSearch.Choice)
            {
                currentSearch.ConfirmPresence(matchSearch.StartedAt);
                return;
            }

            _searches[matchSearch.AccountId] = matchSearch;
        }
    }

    public bool TryRemove(int accountId)
    {
        lock (_searchesLock)
        {
            return _searches.Remove(accountId);
        }
    }

    public bool IsSearching(int accountId)
    {
        lock (_searchesLock)
        {
            return _searches.ContainsKey(accountId);
        }
    }

    public Lookup<DateTime> FindSearchStart(int accountId)
    {
        lock (_searchesLock)
        {
            MatchSearch? matchSearch = _searches.GetValueOrDefault(accountId);
            if (matchSearch is null)
            {
                return Lookup.Missing<DateTime>($"AccountId={accountId}");
            }

            return Lookup.Found(matchSearch.StartedAt);
        }
    }

    public bool IsAwaitingPresence(int accountId)
    {
        lock (_searchesLock)
        {
            MatchSearch? matchSearch = _searches.GetValueOrDefault(accountId);
            if (matchSearch is null)
            {
                return false;
            }

            bool isAwaitingPresence = !matchSearch.IsSearching();
            return isAwaitingPresence;
        }
    }

    public void ConfirmPresence(int accountId, DateTime now)
    {
        lock (_searchesLock)
        {
            MatchSearch? matchSearch = _searches.GetValueOrDefault(accountId);
            if (matchSearch is null)
            {
                return;
            }

            matchSearch.ConfirmPresence(now);
        }
    }

    public PoolReview Review(DateTime now)
    {
        lock (_searchesLock)
        {
            List<MatchSearch> expiredSearches = RemoveExpiredSearches(now);
            List<MatchPairing> pairings = TakePairings(now);
            List<PresenceRequest> presenceRequests = StartPresenceChecks(now);
            return new PoolReview(expiredSearches, pairings, presenceRequests);
        }
    }

    private List<MatchSearch> RemoveExpiredSearches(DateTime now)
    {
        IEnumerable<MatchSearch> unansweredSearches = _searches.Values
            .Where(matchSearch => matchSearch.HasPresenceExpired(now));
        List<MatchSearch> expiredSearches = [.. unansweredSearches];
        RemoveAll(expiredSearches);
        return expiredSearches;
    }

    private void RemoveAll(IEnumerable<MatchSearch> searches)
    {
        foreach (MatchSearch matchSearch in searches)
        {
            _searches.Remove(matchSearch.AccountId);
        }
    }

    private List<MatchPairing> TakePairings(DateTime now)
    {
        IEnumerable<IGrouping<SearchChoice, MatchSearch>> searchesByChoice = _searches.Values
            .Where(matchSearch => matchSearch.IsSearching())
            .GroupBy(matchSearch => matchSearch.Choice);
        var pairings = new List<MatchPairing>();
        foreach (IGrouping<SearchChoice, MatchSearch> choiceSearches in searchesByChoice)
        {
            IEnumerable<MatchPairing> choicePairings = PairWithinChoice(choiceSearches, now);
            pairings.AddRange(choicePairings);
        }

        foreach (MatchPairing pairing in pairings)
        {
            RemoveAll(pairing.Players);
        }

        return pairings;
    }

    private static List<MatchPairing> PairWithinChoice(IGrouping<SearchChoice, MatchSearch> choiceSearches, DateTime now)
    {
        SearchChoice choice = choiceSearches.Key;
        int playersPerMatch = MatchmakingPolicy.GetPlayersPerMatch(choice.GameModeCode);
        IEnumerable<MatchSearch> searchesByWait = choiceSearches.OrderBy(matchSearch => matchSearch.StartedAt);
        List<MatchSearch> waitingSearches = [.. searchesByWait];
        var pairings = new List<MatchPairing>();
        while (waitingSearches.Count >= playersPerMatch)
        {
            MatchSearch longestWaiting = waitingSearches[0];
            waitingSearches.RemoveAt(0);
            List<MatchSearch> players = GatherRivals(longestWaiting, waitingSearches, playersPerMatch, now);
            if (players.Count == playersPerMatch)
            {
                waitingSearches.RemoveAll(players.Contains);
                var pairing = new MatchPairing(choice, players);
                pairings.Add(pairing);
            }
        }

        return pairings;
    }

    private static List<MatchSearch> GatherRivals(
        MatchSearch longestWaiting,
        IEnumerable<MatchSearch> candidates,
        int playersPerMatch,
        DateTime now)
    {
        List<MatchSearch> players = [longestWaiting];
        IEnumerable<MatchSearch> closestCandidates = candidates
            .OrderBy(candidate => Math.Abs(candidate.EloRating - longestWaiting.EloRating));
        foreach (MatchSearch candidate in closestCandidates)
        {
            if (players.Count == playersPerMatch)
            {
                break;
            }

            if (players.TrueForAll(player => player.CanFace(candidate, now)))
            {
                players.Add(candidate);
            }
        }

        return players;
    }

    private List<PresenceRequest> StartPresenceChecks(DateTime now)
    {
        IEnumerable<MatchSearch> idleSearches = _searches.Values
            .Where(matchSearch => matchSearch.ShouldStartPresenceCheck(now));
        var presenceRequests = new List<PresenceRequest>();
        foreach (MatchSearch matchSearch in idleSearches)
        {
            DateTime presenceDeadline = matchSearch.StartPresenceCheck(now);
            var presenceRequest = new PresenceRequest(matchSearch.AccountId, presenceDeadline);
            presenceRequests.Add(presenceRequest);
        }

        return presenceRequests;
    }
}
