using System;
using System.Collections.Generic;
using Bastion.Domain.Matches;
using log4net;

namespace Bastion.Server.Application.Matches.Closure;

/// <inheritdoc/>
public sealed class MatchClosureRetryService : IMatchClosureRetryService
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchClosureRetryService));

    private readonly IMatchCloser _matchCloser;
    private readonly IMatchClosureStore _closureStore;

    public MatchClosureRetryService(IMatchCloser matchCloser, IMatchClosureStore closureStore)
    {
        ArgumentNullException.ThrowIfNull(matchCloser);
        ArgumentNullException.ThrowIfNull(closureStore);

        _matchCloser = matchCloser;
        _closureStore = closureStore;
    }

    /// <inheritdoc/>
    public void RetryDueClosures(DateTime now)
    {
        IReadOnlyList<PendingMatchClosure> dueClosures = _closureStore.ListDue(now);
        foreach (PendingMatchClosure dueClosure in dueClosures)
        {
            RetryClosure(dueClosure, now);
        }
    }

    private void RetryClosure(PendingMatchClosure pendingClosure, DateTime now)
    {
        MatchEnding ending = pendingClosure.Ending;
        Match finishedMatch = ending.FinishedMatch;
        try
        {
            _matchCloser.CompleteClosure(ending);
        }
        catch (MatchRepositoryException ex)
        {
            PostponeAgain(pendingClosure, now, ex);
            return;
        }

        _closureStore.Remove(finishedMatch.MatchId);
        _logger.Info(
            "A kept match closure was saved. "
            + $"MatchId={finishedMatch.MatchId}; IncidentId={pendingClosure.IncidentId}; "
            + $"FailedAttempts={pendingClosure.FailedAttemptCount}");
        _matchCloser.AnnounceEnd(finishedMatch, ending.DecidingAccountId);
    }

    private void PostponeAgain(PendingMatchClosure pendingClosure, DateTime now, MatchRepositoryException cause)
    {
        int failedAttemptCount = pendingClosure.FailedAttemptCount;
        failedAttemptCount++;
        TimeSpan retryDelay = MatchClosurePolicy.GetRetryDelay(failedAttemptCount);
        PendingMatchClosure postponedClosure = pendingClosure with
        {
            FailedAttemptCount = failedAttemptCount,
            NextAttemptAt = now + retryDelay,
        };
        _closureStore.Keep(postponedClosure);
        _logger.Warn(
            "A kept match closure failed again. "
            + $"MatchId={pendingClosure.Ending.FinishedMatch.MatchId}; IncidentId={pendingClosure.IncidentId}; "
            + $"FailedAttempts={failedAttemptCount}; NextAttemptAt={postponedClosure.NextAttemptAt:O}",
            cause);
    }
}
