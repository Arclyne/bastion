using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.Matches;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Matches.Clock;
using log4net;

namespace Bastion.Server.Application.Matches.Closure;

public sealed class MatchCloser : IMatchCloser
{
    private const string IncidentIdFormat = "N";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchCloser));

    private readonly IMatchRepository _matchRepository;
    private readonly IMatchEndNotifier _matchEndNotifier;
    private readonly IMatchClosureStore _closureStore;
    private readonly IMatchReviewLog _reviewLog;
    private readonly ConfirmedMatchSave _confirmedSave;

    public MatchCloser(
        IMatchRepository matchRepository,
        IMatchEndNotifier matchEndNotifier,
        IMatchClosureStore closureStore,
        IMatchReviewLog reviewLog)
    {
        ArgumentNullException.ThrowIfNull(matchRepository);
        ArgumentNullException.ThrowIfNull(matchEndNotifier);
        ArgumentNullException.ThrowIfNull(closureStore);
        ArgumentNullException.ThrowIfNull(reviewLog);

        _matchRepository = matchRepository;
        _matchEndNotifier = matchEndNotifier;
        _closureStore = closureStore;
        _reviewLog = reviewLog;
        _confirmedSave = new ConfirmedMatchSave(matchRepository);
    }

    public void CloseAfterMove(Match finishedMatch, int decidingAccountId, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(finishedMatch);

        MatchEnding ending = CreateEnding(finishedMatch, MatchClosureKind.AfterMove, decidingAccountId);
        Close(ending, now);
    }

    public void CloseWithoutMove(Match finishedMatch, int decidingAccountId, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(finishedMatch);

        MatchEnding ending = CreateEnding(finishedMatch, MatchClosureKind.WithoutMove, decidingAccountId);
        Close(ending, now);
    }

    public void CompleteClosure(MatchEnding ending)
    {
        ArgumentNullException.ThrowIfNull(ending);

        int matchId = ending.FinishedMatch.MatchId;
        if (_confirmedSave.IsStored(matchId, storedMatch => storedMatch.IsFinished()))
        {
            _logger.Info($"The kept result of a match was already saved by an earlier attempt. MatchId={matchId}");
            return;
        }

        SaveEnding(ending);
    }

    public void AnnounceEnd(Match finishedMatch, int decidingAccountId)
    {
        MatchEndNotice notice = DescribeEnd(finishedMatch, decidingAccountId);
        List<int> recipientAccountIds = ListRecipientAccountIds(finishedMatch, decidingAccountId);
        _matchEndNotifier.NotifyMatchEnded(finishedMatch.MatchId, recipientAccountIds, notice);
    }

    public void AnnounceDeparture(Match match, int departingAccountId, DateTime now)
    {
        ParticipationEndNotice notice = DescribeDeparture(match, departingAccountId, now);
        List<int> recipientAccountIds = ListRecipientAccountIds(match, departingAccountId);
        _matchEndNotifier.NotifyParticipationEnded(match.MatchId, recipientAccountIds, notice);
    }

    public void SettleOverdue(Match match, DateTime now)
    {
        ExpireOverdueClock(match, now);
        if (match.HasAbsenceToResolve(now))
        {
            ResolveAbsence(match, now);
        }
    }

    public void ExpireOverdueClock(Match match, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(match);

        if (_reviewLog.HasFallenBehind(now))
        {
            match.ForgivePause(now);
        }

        if (match.HasClockRunOut(now))
        {
            ExpireClock(match, now);
        }
    }

    public void ExpireClock(Match match, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(match);

        Participation timedOut = match.GetTurnParticipation();
        match.ExpireClock(now);
        _logger.Info($"A clock ran out. AccountId={timedOut.AccountId}; MatchId={match.MatchId}");
        if (match.IsFinished())
        {
            CloseWithoutMove(match, timedOut.AccountId, now);
            AnnounceEnd(match, timedOut.AccountId);
            return;
        }

        byte boardSize = MatchBoardSize.Find(_matchRepository, match);
        match.SkipBlockedPlayers(boardSize);
        SaveDeparture(match, timedOut.AccountId);
        AnnounceDeparture(match, timedOut.AccountId, now);
    }

    public void ResolveAbsence(Match match, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(match);

        byte boardSize = MatchBoardSize.Find(_matchRepository, match);
        int absentAccountId = match.ResolveAbsence(now, boardSize);
        bool isMatchOver = match.IsFinished();
        _logger.Info(
            $"A player who did not come back left by disconnection, without elo. AccountId={absentAccountId}; "
            + $"MatchId={match.MatchId}; IsMatchOver={isMatchOver}");
        if (isMatchOver)
        {
            CloseWithoutMove(match, absentAccountId, now);
            AnnounceEnd(match, absentAccountId);
            return;
        }

        SaveDeparture(match, absentAccountId);
        AnnounceDeparture(match, absentAccountId, now);
    }

    public MatchEndNotice DescribeEnd(Match finishedMatch, int decidingAccountId)
    {
        ArgumentNullException.ThrowIfNull(finishedMatch);

        Participation deciding = finishedMatch.GetParticipation(decidingAccountId);
        MatchEndReason endReason = finishedMatch.EndReason.GetValueOrDefault();
        DateTime endedAt = finishedMatch.EndedAt.GetValueOrDefault();
        bool isRanked = finishedMatch.MatchType == MatchType.Ranked;
        int playedSeconds = CountPlayedSeconds(finishedMatch, endedAt);
        List<PlayerStanding> standings = ListStandings(finishedMatch);
        return new MatchEndNotice
        {
            EndReason = endReason,
            DecidingTurnOrder = deciding.TurnOrder,
            IsRanked = isRanked,
            MoveCount = finishedMatch.Moves.Count,
            PlayedSeconds = playedSeconds,
            Standings = standings,
        };
    }

    public ParticipationEndNotice DescribeDeparture(Match match, int departingAccountId, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(match);

        Participation departing = match.GetParticipation(departingAccountId);
        MatchEndReason endReason = departing.EndReason.GetValueOrDefault();
        int activePlayerCount = match.CountActivePlayers();
        short nextMoveNumber = match.GetNextMoveNumber();
        int playedSeconds = CountPlayedSeconds(match, now);
        bool isRanked = match.MatchType == MatchType.Ranked;
        List<PlayerStanding> standings = ListDepartureStandings(match, departing);
        return new ParticipationEndNotice
        {
            EndReason = endReason,
            DepartingTurnOrder = departing.TurnOrder,
            ActivePlayerCount = activePlayerCount,
            IsRanked = isRanked,
            NextTurnOrder = match.CurrentTurnOrder,
            NextMoveNumber = nextMoveNumber,
            MoveCount = match.Moves.Count,
            PlayedSeconds = playedSeconds,
            Standings = standings,
        };
    }

    private static MatchEnding CreateEnding(Match finishedMatch, MatchClosureKind closureKind, int decidingAccountId)
    {
        return new MatchEnding
        {
            FinishedMatch = finishedMatch,
            ClosureKind = closureKind,
            DecidingAccountId = decidingAccountId,
        };
    }

    private void Close(MatchEnding ending, DateTime now)
    {
        try
        {
            SaveEnding(ending);
        }
        catch (MatchRepositoryException ex)
        {
            PendingMatchClosure pendingClosure = KeepForRetry(ending, now, ex);
            throw new MatchClosurePendingException(pendingClosure.IncidentId, ex);
        }
    }

    private void SaveEnding(MatchEnding ending)
    {
        MatchClosure closure = PrepareClosure(ending.FinishedMatch);
        Action saveClosure = () => SaveClosure(closure, ending.ClosureKind);
        _confirmedSave.Run(ending.FinishedMatch.MatchId, saveClosure, storedMatch => storedMatch.IsFinished());
        LogClosure(ending.FinishedMatch);
    }

    private PendingMatchClosure KeepForRetry(MatchEnding ending, DateTime now, MatchRepositoryException cause)
    {
        var incidentGuid = Guid.NewGuid();
        string incidentId = incidentGuid.ToString(IncidentIdFormat);
        TimeSpan retryDelay = MatchClosurePolicy.GetRetryDelay(MatchClosurePolicy.FirstFailedAttemptCount);
        var pendingClosure = new PendingMatchClosure
        {
            Ending = ending,
            IncidentId = incidentId,
            FailedAttemptCount = MatchClosurePolicy.FirstFailedAttemptCount,
            NextAttemptAt = now + retryDelay,
        };
        _closureStore.Keep(pendingClosure);
        _logger.Error(
            "A match could not be closed; its result is kept to try again. "
            + $"MatchId={ending.FinishedMatch.MatchId}; IncidentId={incidentId}",
            cause);
        return pendingClosure;
    }

    private void SaveDeparture(Match match, int departingAccountId)
    {
        Action saveDeparture = () => _matchRepository.SaveDeparture(match);
        _confirmedSave.Run(match.MatchId, saveDeparture, storedMatch => !storedMatch.IsPlayedBy(departingAccountId));
    }

    private void SaveClosure(MatchClosure closure, MatchClosureKind closureKind)
    {
        switch (closureKind)
        {
            case MatchClosureKind.AfterMove:
                _matchRepository.SaveFinalMove(closure);
                break;
            case MatchClosureKind.WithoutMove:
                _matchRepository.SaveClosureWithoutMove(closure);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(closureKind), closureKind, "Unknown closure kind.");
        }
    }

    private MatchClosure PrepareClosure(Match finishedMatch)
    {
        if (!finishedMatch.IsFinished())
        {
            throw new InvalidOperationException(
                $"Only a finished match can be closed. MatchId={finishedMatch.MatchId}");
        }

        if (!finishedMatch.ShouldAwardElo())
        {
            return new MatchClosure(finishedMatch, [], []);
        }

        if (!finishedMatch.CanBeRated())
        {
            _logger.Error(
                "A ranked match closed without elo because a player has no initial elo. "
                + $"MatchId={finishedMatch.MatchId}");
            return new MatchClosure(finishedMatch, [], []);
        }

        finishedMatch.Rate();
        return RecordStatistics(finishedMatch);
    }

    private MatchClosure RecordStatistics(Match ratedMatch)
    {
        List<Participation> ratedParticipations = ListRatedParticipations(ratedMatch);
        List<int> accountIds = ListAccountIds(ratedParticipations);
        IReadOnlyList<ModeStatistic> storedStatistics = _matchRepository.FindModeStatistics(
            ratedMatch.GameModeId,
            accountIds);
        List<ModeStatistic> startedStatistics = [];
        foreach (Participation participation in ratedParticipations)
        {
            ModeStatistic? statistic = storedStatistics.FirstOrDefault(
                candidate => candidate.AccountId == participation.AccountId);
            if (statistic is null)
            {
                statistic = ModeStatistic.StartFor(participation.AccountId, ratedMatch.GameModeId);
                startedStatistics.Add(statistic);
            }

            RecordParticipation(ratedMatch, participation, statistic);
        }

        return new MatchClosure(ratedMatch, storedStatistics, startedStatistics);
    }

    private static List<Participation> ListRatedParticipations(Match ratedMatch)
    {
        IEnumerable<Participation> ratedParticipations = ratedMatch.Participations
            .Where(participation => participation.FinalElo.HasValue);
        return [.. ratedParticipations];
    }

    private static List<int> ListAccountIds(List<Participation> participations)
    {
        IEnumerable<int> accountIds = participations.Select(participation => participation.AccountId);
        return [.. accountIds];
    }

    private static void RecordParticipation(Match ratedMatch, Participation participation, ModeStatistic statistic)
    {
        ParticipationResult result = participation.Result.GetValueOrDefault();
        short initialElo = participation.InitialElo.GetValueOrDefault();
        short finalElo = participation.FinalElo.GetValueOrDefault();
        int eloChangeNumber = finalElo - initialElo;
        short eloChange = (short)eloChangeNumber;
        DateTime endedAt = ratedMatch.EndedAt.GetValueOrDefault();
        statistic.RecordMatch(result, eloChange, endedAt);
        if (ratedMatch.HasAbandoned(participation.AccountId))
        {
            statistic.RecordAbandonment();
        }
    }

    private static void LogClosure(Match closedMatch)
    {
        _logger.Info(
            $"A match closed. MatchId={closedMatch.MatchId}; EndReason={closedMatch.EndReason}; "
            + $"MatchType={closedMatch.MatchType}");
    }

    private static int CountPlayedSeconds(Match match, DateTime until)
    {
        TimeSpan playedTime = until - match.StartedAt;
        double playedSeconds = Math.Max(playedTime.TotalSeconds, 0);
        int wholeSeconds = (int)playedSeconds;
        return wholeSeconds;
    }

    private static List<PlayerStanding> ListStandings(Match match)
    {
        IEnumerable<PlayerStanding> standings = match.Participations
            .OrderBy(participation => participation.TurnOrder)
            .Select(ToStanding);
        return [.. standings];
    }

    private static List<PlayerStanding> ListDepartureStandings(Match match, Participation departing)
    {
        List<PlayerStanding> standings = ListStandings(match);
        Lookup<short> decidedElo = match.FindDecidedFinalElo(departing.AccountId);
        if (!decidedElo.IsFound)
        {
            return standings;
        }

        int departingIndex = standings.FindIndex(standing => standing.TurnOrder == departing.TurnOrder);
        standings[departingIndex] = standings[departingIndex] with { FinalElo = decidedElo.GetValue() };
        return standings;
    }

    private static PlayerStanding ToStanding(Participation participation)
    {
        return new PlayerStanding
        {
            TurnOrder = participation.TurnOrder,
            Result = participation.Result,
            Placement = participation.Placement,
            EndReason = participation.EndReason,
            InitialElo = participation.InitialElo,
            FinalElo = participation.FinalElo,
            RemainingWalls = participation.RemainingWalls,
        };
    }

    private static List<int> ListRecipientAccountIds(Match match, int decidingAccountId)
    {
        IEnumerable<int> recipientAccountIds = match.Participations
            .Select(participation => participation.AccountId)
            .Where(accountId => accountId == decidingAccountId || !match.HasAbandoned(accountId));
        return [.. recipientAccountIds];
    }
}
