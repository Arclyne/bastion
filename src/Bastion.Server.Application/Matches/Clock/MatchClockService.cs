using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.Matches;
using Bastion.Server.Application.Matches.Closure;
using log4net;

namespace Bastion.Server.Application.Matches.Clock;

/// <inheritdoc/>
public sealed class MatchClockService : IMatchClockService
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchClockService));

    private readonly IMatchRepository _matchRepository;
    private readonly IMatchCloser _matchCloser;
    private readonly IMatchGate _matchGate;
    private readonly IMatchReviewLog _reviewLog;
    private readonly TimeProvider _timeProvider;

    public MatchClockService(
        IMatchRepository matchRepository,
        IMatchCloser matchCloser,
        IMatchGate matchGate,
        IMatchReviewLog reviewLog,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(matchRepository);
        ArgumentNullException.ThrowIfNull(matchCloser);
        ArgumentNullException.ThrowIfNull(matchGate);
        ArgumentNullException.ThrowIfNull(reviewLog);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _matchRepository = matchRepository;
        _matchCloser = matchCloser;
        _matchGate = matchGate;
        _reviewLog = reviewLog;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public void ExpireRunOutClocks(DateTime now)
    {
        if (_matchGate.IsClosed)
        {
            return;
        }

        if (_reviewLog.HasFallenBehind(now))
        {
            ForgivePauses(now);
        }

        IReadOnlyList<int> matchIds = _matchRepository.FindMatchIdsWithRunOutClock(now);
        RecordReview();
        foreach (int matchId in matchIds)
        {
            Action expireClock = () => ExpireClockOfMatch(matchId, now);
            TryExpireClock(matchId, expireClock);
            RecordReview();
        }
    }

    /// <inheritdoc/>
    public void ResolveAbsences(DateTime now)
    {
        if (_matchGate.IsClosed)
        {
            return;
        }

        IReadOnlyList<int> matchIds = _matchRepository.FindMatchIdsWithAbsentPlayer(now);
        foreach (int matchId in matchIds)
        {
            Action resolveAbsence = () => ResolveAbsenceOfMatch(matchId, now);
            TryExpireClock(matchId, resolveAbsence);
            RecordReview();
        }
    }

    private void ForgivePauses(DateTime now)
    {
        IReadOnlyList<Match> matches = _matchRepository.FindMatchesInProgress();
        IEnumerable<int> playableMatchIds = matches
            .Select(match => match.MatchId)
            .Where(matchId => !_matchGate.HasPendingClosure(matchId));
        foreach (int matchId in playableMatchIds)
        {
            TryForgivePause(matchId, now);
        }

        _logger.Warn(
            "The clocks were not reviewed for a while; the time of that pause is not counted. "
            + $"MatchCount={matches.Count}");
    }

    private void RecordReview()
    {
        DateTimeOffset reviewedAt = _timeProvider.GetUtcNow();
        _reviewLog.RecordReview(reviewedAt.UtcDateTime);
    }

    private void TryForgivePause(int matchId, DateTime now)
    {
        Action forgivePause = () => ForgivePauseOfMatch(matchId, now);
        try
        {
            _matchGate.Run(matchId, forgivePause);
        }
        catch (MatchClosurePendingException ex)
        {
            _logger.Info(
                "The match ended before its pause was taken off the clock. "
                + $"MatchId={matchId}; IncidentId={ex.IncidentId}");
        }
    }

    private void ForgivePauseOfMatch(int matchId, DateTime now)
    {
        Lookup<Match> foundMatch = _matchRepository.FindMatch(matchId);
        if (!foundMatch.IsFound)
        {
            return;
        }

        Match match = foundMatch.GetValue();
        match.ForgivePause(now);
        _matchRepository.SaveConnection(match);
    }

    private void TryExpireClock(int matchId, Action expireClock)
    {
        if (_matchGate.HasPendingClosure(matchId))
        {
            return;
        }

        try
        {
            _matchGate.Run(matchId, expireClock);
        }
        catch (MatchClosurePendingException ex)
        {
            _logger.Warn(
                $"A timeout ended the match but its closure is kept to try again. MatchId={matchId}; "
                + $"IncidentId={ex.IncidentId}",
                ex);
        }
        catch (MatchRepositoryException ex)
        {
            _logger.Error($"A timeout of the match could not be applied; it is tried again. MatchId={matchId}", ex);
        }
    }

    private void ExpireClockOfMatch(int matchId, DateTime now)
    {
        Lookup<Match> foundMatch = _matchRepository.FindMatch(matchId);
        if (!foundMatch.IsFound)
        {
            return;
        }

        Match match = foundMatch.GetValue();
        if (!match.HasClockRunOut(now))
        {
            return;
        }

        _matchCloser.ExpireClock(match, now);
    }

    private void ResolveAbsenceOfMatch(int matchId, DateTime now)
    {
        Lookup<Match> foundMatch = _matchRepository.FindMatch(matchId);
        if (!foundMatch.IsFound)
        {
            return;
        }

        Match match = foundMatch.GetValue();
        if (!match.HasAbsenceToResolve(now))
        {
            return;
        }

        _matchCloser.ResolveAbsence(match, now);
    }
}
