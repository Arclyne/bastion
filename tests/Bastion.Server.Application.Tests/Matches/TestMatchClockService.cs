using System;
using System.Linq;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Clock;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Tests.Fakes;
using Bastion.Server.Application.Tests.GameModes;
using Xunit;

namespace Bastion.Server.Application.Tests.Matches;

public sealed class TestMatchClockService
{
    private const int MatchId = 31;
    private const int UnknownMatchId = 99;
    private const int FirstAccountId = 12;
    private const int SecondAccountId = 13;
    private const short StartingElo = 1000;
    private const byte ClockMinutes = 5;
    private const string IncidentId = "incident";

    private static readonly DateTime _startedAt = new(2026, 11, 19, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _beforeClockRanOut = new(2026, 11, 19, 18, 4, 0, DateTimeKind.Utc);
    private static readonly DateTime _afterClockRanOut = new(2026, 11, 19, 18, 6, 0, DateTimeKind.Utc);
    private static readonly DateTime _reviewFinishedAt = new(2026, 11, 19, 18, 6, 7, DateTimeKind.Utc);
    private static readonly DateTime _nextReviewAt = new(2026, 11, 19, 18, 6, 8, DateTimeKind.Utc);

    private readonly FakeMatchRepository _matchRepository = new();
    private readonly FakeMatchEndNotifier _matchEndNotifier = new();
    private readonly MatchClosureStore _closureStore = new();
    private readonly MatchReviewLog _reviewLog = new();
    private readonly MatchGate _matchGate;
    private readonly MatchClockService _matchClockService;

    public TestMatchClockService()
    {
        _matchGate = new MatchGate(_closureStore);
        _matchClockService = CreateClockService(_matchGate);
    }

    [Fact]
    public void ExpireRunOutClocks_ClockRanOut_SavesClosure()
    {
        AddRankedMatch();

        _matchClockService.ExpireRunOutClocks(_afterClockRanOut);

        Assert.Single(_matchRepository.ClosuresSavedWithoutMove);
    }

    [Fact]
    public void ExpireRunOutClocks_ClockRanOut_AnnouncesTimeout()
    {
        AddRankedMatch();

        _matchClockService.ExpireRunOutClocks(_afterClockRanOut);

        NotifiedMatchEnd notified = _matchEndNotifier.NotifiedMatchEnds.Single();
        Assert.Equal(MatchEndReason.Timeout, notified.Notice.EndReason);
    }

    [Fact]
    public void ExpireRunOutClocks_ClockLeft_SavesNothing()
    {
        AddRankedMatch();

        _matchClockService.ExpireRunOutClocks(_beforeClockRanOut);

        Assert.Empty(_matchRepository.ClosuresSavedWithoutMove);
    }

    [Fact]
    public void ExpireRunOutClocks_MatchNoLongerStored_SavesNothing()
    {
        _matchRepository.MatchIdsWithRunOutClock.Add(UnknownMatchId);

        _matchClockService.ExpireRunOutClocks(_afterClockRanOut);

        Assert.Empty(_matchRepository.ClosuresSavedWithoutMove);
    }

    [Fact]
    public void ExpireRunOutClocks_MatchCannotBeRead_ThrowsNothing()
    {
        AddRankedMatch();
        _matchRepository.MatchReadFailure = new MatchRepositoryException("The match could not be read.");

        Action expireRunOutClocks = () => _matchClockService.ExpireRunOutClocks(_afterClockRanOut);

        Exception? failure = Record.Exception(expireRunOutClocks);
        Assert.Null(failure);
    }

    [Fact]
    public void ExpireRunOutClocks_ClosureNotSaved_KeepsItToTryAgain()
    {
        Match match = AddRankedMatch();
        _matchRepository.ClosureSaveFailure = new MatchRepositoryException();

        _matchClockService.ExpireRunOutClocks(_afterClockRanOut);

        Assert.True(_closureStore.Find(match.MatchId).IsFound);
    }

    [Fact]
    public void ExpireRunOutClocks_ClosureNotSaved_ThrowsNothing()
    {
        AddRankedMatch();
        _matchRepository.ClosureSaveFailure = new MatchRepositoryException();

        Action expireRunOutClocks = () => _matchClockService.ExpireRunOutClocks(_afterClockRanOut);

        Exception? failure = Record.Exception(expireRunOutClocks);
        Assert.Null(failure);
    }

    [Fact]
    public void ExpireRunOutClocks_ClosurePending_LeavesTheMatchAlone()
    {
        Match match = AddRankedMatchUnderItsOwnId();
        KeepPendingClosure(match);

        _matchClockService.ExpireRunOutClocks(_afterClockRanOut);

        Assert.Empty(_matchRepository.ClosuresSavedWithoutMove);
    }

    [Fact]
    public void ExpireRunOutClocks_AfterAPause_KeepsTheMatchGoing()
    {
        Match match = AddRankedMatchInProgress();
        _reviewLog.RecordReview(_beforeClockRanOut);

        _matchClockService.ExpireRunOutClocks(_afterClockRanOut);

        Assert.False(match.IsFinished());
    }

    [Fact]
    public void ExpireRunOutClocks_AfterAPause_SavesTheTurnFromNow()
    {
        AddRankedMatchInProgress();
        _reviewLog.RecordReview(_beforeClockRanOut);

        _matchClockService.ExpireRunOutClocks(_afterClockRanOut);

        Match savedMatch = _matchRepository.MatchesSavedWithConnection.Single();
        Assert.Equal(_afterClockRanOut, savedMatch.TurnStartedAt);
    }

    [Fact]
    public void ExpireRunOutClocks_ReviewedRecently_ForgivesNothing()
    {
        AddRankedMatchInProgress();
        _reviewLog.RecordReview(_afterClockRanOut - MatchReviewLog.LongestGap);

        _matchClockService.ExpireRunOutClocks(_afterClockRanOut);

        Assert.Single(_matchRepository.ClosuresSavedWithoutMove);
    }

    [Fact]
    public void ExpireRunOutClocks_AfterAPause_CountsAgainAsReviewed()
    {
        AddRankedMatchInProgress();
        _reviewLog.RecordReview(_beforeClockRanOut);

        _matchClockService.ExpireRunOutClocks(_afterClockRanOut);

        Assert.False(_reviewLog.HasFallenBehind(_afterClockRanOut));
    }

    [Fact]
    public void ExpireRunOutClocks_ReviewLongerThanTheGap_IsNotAPause()
    {
        AddRankedMatchInProgress();
        _reviewLog.RecordReview(_beforeClockRanOut);

        _matchClockService.ExpireRunOutClocks(_afterClockRanOut);

        Assert.False(_reviewLog.HasFallenBehind(_nextReviewAt));
    }

    [Fact]
    public void ResolveAbsences_LongerThanTheGap_IsNotAPause()
    {
        _matchRepository.MatchIdsWithAbsentPlayer.Add(UnknownMatchId);
        _reviewLog.RecordReview(_afterClockRanOut);

        _matchClockService.ResolveAbsences(_afterClockRanOut);

        Assert.False(_reviewLog.HasFallenBehind(_nextReviewAt));
    }

    [Fact]
    public void ExpireRunOutClocks_MatchEndsWhileItsPauseIsForgiven_StillReviewsTheClocks()
    {
        AddRankedMatchInProgress();
        _reviewLog.RecordReview(_beforeClockRanOut);
        var closingGate = new ClosingMatchGate(IncidentId);
        MatchClockService matchClockService = CreateClockService(closingGate);

        matchClockService.ExpireRunOutClocks(_afterClockRanOut);

        Assert.False(_reviewLog.HasFallenBehind(_nextReviewAt));
    }

    [Fact]
    public void ExpireRunOutClocks_PauseNotSaved_StaysBehind()
    {
        AddRankedMatchInProgress();
        _reviewLog.RecordReview(_beforeClockRanOut);
        _matchRepository.ChangeSaveFailure = new MatchRepositoryException();
        Action expireRunOutClocks = () => _matchClockService.ExpireRunOutClocks(_afterClockRanOut);

        _ = Record.Exception(expireRunOutClocks);

        Assert.True(_reviewLog.HasFallenBehind(_afterClockRanOut));
    }

    [Fact]
    public void ExpireRunOutClocks_AfterAPauseWithAPendingClosure_LeavesTheMatchAlone()
    {
        Match match = AddRankedMatchInProgress();
        KeepPendingClosure(match);
        _reviewLog.RecordReview(_beforeClockRanOut);

        _matchClockService.ExpireRunOutClocks(_afterClockRanOut);

        Assert.Empty(_matchRepository.MatchesSavedWithConnection);
    }

    [Fact]
    public void ExpireRunOutClocks_ClocksCannotBeListed_IsNotAReview()
    {
        _reviewLog.RecordReview(_beforeClockRanOut);
        _matchRepository.RunOutClockListFailure = new MatchRepositoryException();
        Action expireRunOutClocks = () => _matchClockService.ExpireRunOutClocks(
            _beforeClockRanOut + MatchReviewLog.LongestGap);

        _ = Record.Exception(expireRunOutClocks);

        Assert.True(_reviewLog.HasFallenBehind(_afterClockRanOut));
    }

    [Fact]
    public void ResolveAbsences_AfterAPause_WaitsTheWholeDelayAgain()
    {
        Match match = AddRankedMatchInProgress();
        match.Disconnect(SecondAccountId, _beforeClockRanOut);
        _matchRepository.MatchIdsWithAbsentPlayer.Add(match.MatchId);
        _reviewLog.RecordReview(_beforeClockRanOut);
        _matchClockService.ExpireRunOutClocks(_afterClockRanOut);

        _matchClockService.ResolveAbsences(_afterClockRanOut);

        Assert.Empty(_matchRepository.ClosuresSavedWithoutMove);
    }

    [Fact]
    public void ResolveAbsences_AwayTheWholeDelay_SavesTheClosure()
    {
        Match match = AddRankedMatch();
        match.Disconnect(SecondAccountId, _beforeClockRanOut);
        _matchRepository.MatchIdsWithAbsentPlayer.Add(MatchId);

        _matchClockService.ResolveAbsences(_beforeClockRanOut + MatchConnectionPolicy.ReturnDelay);

        Assert.Single(_matchRepository.ClosuresSavedWithoutMove);
    }

    [Fact]
    public void ResolveAbsences_AwayTheWholeDelay_AnnouncesTheAbsentPlayerAsDeciding()
    {
        Match match = AddRankedMatch();
        match.Disconnect(SecondAccountId, _beforeClockRanOut);
        _matchRepository.MatchIdsWithAbsentPlayer.Add(MatchId);

        _matchClockService.ResolveAbsences(_beforeClockRanOut + MatchConnectionPolicy.ReturnDelay);

        NotifiedMatchEnd notified = _matchEndNotifier.NotifiedMatchEnds.Single();
        Assert.Equal(Match.SecondTurnOrder, notified.Notice.DecidingTurnOrder);
    }

    [Fact]
    public void ResolveAbsences_CameBack_SavesNothing()
    {
        Match match = AddRankedMatch();
        match.Disconnect(SecondAccountId, _beforeClockRanOut);
        match.Reconnect(SecondAccountId);
        _matchRepository.MatchIdsWithAbsentPlayer.Add(MatchId);

        _matchClockService.ResolveAbsences(_beforeClockRanOut + MatchConnectionPolicy.ReturnDelay);

        Assert.Empty(_matchRepository.ClosuresSavedWithoutMove);
    }

    [Fact]
    public void ResolveAbsences_AwayTheWholeDelay_AnnouncesDisconnection()
    {
        Match match = AddRankedMatch();
        match.Disconnect(SecondAccountId, _beforeClockRanOut);
        _matchRepository.MatchIdsWithAbsentPlayer.Add(MatchId);

        _matchClockService.ResolveAbsences(_beforeClockRanOut + MatchConnectionPolicy.ReturnDelay);

        NotifiedMatchEnd notified = _matchEndNotifier.NotifiedMatchEnds.Single();
        Assert.Equal(MatchEndReason.Disconnection, notified.Notice.EndReason);
    }

    [Fact]
    public void ResolveAbsences_BothPlayersAway_SavesTheClosure()
    {
        Match match = AddRankedMatch();
        match.Disconnect(FirstAccountId, _beforeClockRanOut);
        match.Disconnect(SecondAccountId, _beforeClockRanOut);
        _matchRepository.MatchIdsWithAbsentPlayer.Add(MatchId);

        _matchClockService.ResolveAbsences(_beforeClockRanOut + MatchConnectionPolicy.ReturnDelay);

        Assert.Single(_matchRepository.ClosuresSavedWithoutMove);
    }

    [Fact]
    public void ExpireRunOutClocks_AfterAPauseWithAMatchNoLongerStored_SavesNothing()
    {
        Match match = AddRankedMatchInProgress();
        _matchRepository.MatchesById.Clear();
        _matchRepository.MatchIdsWithRunOutClock.Clear();
        _reviewLog.RecordReview(_beforeClockRanOut);

        _matchClockService.ExpireRunOutClocks(_afterClockRanOut);

        Assert.DoesNotContain(match, _matchRepository.MatchesSavedWithConnection);
    }

    [Fact]
    public void ResolveAbsences_MatchNoLongerStored_SavesNothing()
    {
        _matchRepository.MatchIdsWithAbsentPlayer.Add(UnknownMatchId);

        _matchClockService.ResolveAbsences(_afterClockRanOut);

        Assert.Empty(_matchRepository.ClosuresSavedWithoutMove);
    }

    [Fact]
    public void ExpireRunOutClocks_MatchesNotRecoveredYet_IsNotAReview()
    {
        _reviewLog.RecordReview(_beforeClockRanOut);
        _matchGate.Close();

        _matchClockService.ExpireRunOutClocks(_afterClockRanOut);

        Assert.True(_reviewLog.HasFallenBehind(_nextReviewAt));
    }

    [Fact]
    public void ResolveAbsences_MatchesNotRecoveredYet_IsNotAReview()
    {
        _reviewLog.RecordReview(_beforeClockRanOut);
        _matchRepository.MatchIdsWithAbsentPlayer.Add(MatchId);
        _matchGate.Close();

        _matchClockService.ResolveAbsences(_afterClockRanOut);

        Assert.True(_reviewLog.HasFallenBehind(_nextReviewAt));
    }

    private MatchClockService CreateClockService(IMatchGate matchGate)
    {
        var matchCloser = new MatchCloser(_matchRepository, _matchEndNotifier, _closureStore, _reviewLog);
        return new MatchClockService(
            _matchRepository,
            matchCloser,
            matchGate,
            _reviewLog,
            new FixedTimeProvider(_reviewFinishedAt));
    }

    private Match AddRankedMatch()
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        var format = new MatchFormat(classicMode, ClockMinutes);
        MatchEntrant[] entrants =
        [
            new(FirstAccountId, StartingElo),
            new(SecondAccountId, StartingElo),
        ];
        var match = Match.StartRanked(format, entrants, _startedAt);
        _matchRepository.MatchesById[MatchId] = match;
        _matchRepository.MatchIdsWithRunOutClock.Add(MatchId);
        return match;
    }

    private Match AddRankedMatchInProgress()
    {
        Match match = AddRankedMatchUnderItsOwnId();
        _matchRepository.MatchesInProgress.Add(match);
        return match;
    }

    private Match AddRankedMatchUnderItsOwnId()
    {
        Match match = AddRankedMatch();
        _matchRepository.MatchesById[match.MatchId] = match;
        _matchRepository.MatchIdsWithRunOutClock.Clear();
        _matchRepository.MatchIdsWithRunOutClock.Add(match.MatchId);
        return match;
    }

    private void KeepPendingClosure(Match match)
    {
        var pendingClosure = new PendingMatchClosure
        {
            Ending = new MatchEnding
            {
                FinishedMatch = match,
                ClosureKind = MatchClosureKind.WithoutMove,
                DecidingAccountId = FirstAccountId,
            },
            IncidentId = IncidentId,
            FailedAttemptCount = MatchClosurePolicy.FirstFailedAttemptCount,
            NextAttemptAt = _afterClockRanOut,
        };
        _closureStore.Keep(pendingClosure);
    }
}
