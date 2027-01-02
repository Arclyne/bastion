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

public sealed class TestMatchClosureRetryService
{
    private const int LeaverAccountId = 12;
    private const int WinnerAccountId = 13;
    private const short StartingElo = 1000;
    private const byte ClockMinutes = 5;
    private const int TwoFailedAttempts = 2;

    private static readonly DateTime _startedAt = new(2026, 11, 29, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _endedAt = new(2026, 11, 29, 18, 7, 0, DateTimeKind.Utc);
    private static readonly DateTime _firstRetryAt = new(2026, 11, 29, 18, 7, 1, DateTimeKind.Utc);
    private static readonly DateTime _secondRetryAt = new(2026, 11, 29, 18, 7, 3, DateTimeKind.Utc);

    private readonly FakeMatchRepository _matchRepository = new();
    private readonly FakeMatchEndNotifier _matchEndNotifier = new();
    private readonly MatchClosureStore _closureStore = new();
    private readonly MatchReviewLog _reviewLog = new();
    private readonly MatchCloser _matchCloser;
    private readonly MatchClosureRetryService _retryService;

    public TestMatchClosureRetryService()
    {
        _matchCloser = new MatchCloser(_matchRepository, _matchEndNotifier, _closureStore, _reviewLog);
        _retryService = new MatchClosureRetryService(_matchCloser, _closureStore);
    }

    [Fact]
    public void RetryDueClosures_DatabaseBack_SavesTheClosure()
    {
        KeepFailedClosure();
        _matchRepository.ClosureSaveFailure = null;

        _retryService.RetryDueClosures(_firstRetryAt);

        Assert.Single(_matchRepository.ClosuresSavedWithoutMove);
    }

    [Fact]
    public void RetryDueClosures_DatabaseBack_ForgetsTheClosure()
    {
        Match match = KeepFailedClosure();
        _matchRepository.ClosureSaveFailure = null;

        _retryService.RetryDueClosures(_firstRetryAt);

        Assert.False(_closureStore.Find(match.MatchId).IsFound);
    }

    [Fact]
    public void RetryDueClosures_DatabaseBack_AnnouncesTheEnd()
    {
        KeepFailedClosure();
        _matchRepository.ClosureSaveFailure = null;

        _retryService.RetryDueClosures(_firstRetryAt);

        NotifiedMatchEnd notified = _matchEndNotifier.NotifiedMatchEnds.Single();
        Assert.Equal(MatchEndReason.Abandonment, notified.Notice.EndReason);
    }

    [Fact]
    public void RetryDueClosures_StillFailing_WaitsTwiceAsLong()
    {
        Match match = KeepFailedClosure();

        _retryService.RetryDueClosures(_firstRetryAt);

        PendingMatchClosure postponedClosure = _closureStore.Find(match.MatchId).GetValue();
        Assert.Equal(_secondRetryAt, postponedClosure.NextAttemptAt);
    }

    [Fact]
    public void RetryDueClosures_StillFailing_CountsTheFailedAttempt()
    {
        Match match = KeepFailedClosure();

        _retryService.RetryDueClosures(_firstRetryAt);

        PendingMatchClosure postponedClosure = _closureStore.Find(match.MatchId).GetValue();
        Assert.Equal(TwoFailedAttempts, postponedClosure.FailedAttemptCount);
    }

    [Fact]
    public void RetryDueClosures_StillFailing_AnnouncesNothing()
    {
        KeepFailedClosure();

        _retryService.RetryDueClosures(_firstRetryAt);

        Assert.Empty(_matchEndNotifier.NotifiedMatchEnds);
    }

    [Fact]
    public void RetryDueClosures_AttemptNotDue_TriesNothing()
    {
        KeepFailedClosure();
        _matchRepository.ClosureSaveFailure = null;

        _retryService.RetryDueClosures(_endedAt);

        Assert.Empty(_matchRepository.ClosuresSavedWithoutMove);
    }

    [Fact]
    public void RetryDueClosures_SavedByAnEarlierAttempt_DoesNotSaveItAgain()
    {
        KeepClosureSavedWithoutConfirmation();

        _retryService.RetryDueClosures(_firstRetryAt);

        Assert.Empty(_matchRepository.ClosuresSavedWithoutMove);
    }

    [Fact]
    public void RetryDueClosures_SavedByAnEarlierAttempt_AnnouncesTheEnd()
    {
        KeepClosureSavedWithoutConfirmation();

        _retryService.RetryDueClosures(_firstRetryAt);

        Assert.Single(_matchEndNotifier.NotifiedMatchEnds);
    }

    [Fact]
    public void RetryDueClosures_SavedByAnEarlierAttempt_ForgetsTheClosure()
    {
        Match match = KeepClosureSavedWithoutConfirmation();

        _retryService.RetryDueClosures(_firstRetryAt);

        Assert.False(_closureStore.Find(match.MatchId).IsFound);
    }

    private Match KeepClosureSavedWithoutConfirmation()
    {
        Match match = KeepFailedClosure();
        _matchRepository.ClosureSaveFailure = null;
        _matchRepository.MatchesById[match.MatchId] = match;
        return match;
    }

    private Match KeepFailedClosure()
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        var format = new MatchFormat(classicMode, ClockMinutes);
        MatchEntrant[] entrants =
        [
            new(LeaverAccountId, StartingElo),
            new(WinnerAccountId, StartingElo),
        ];
        var match = Match.StartRanked(format, entrants, _startedAt);
        match.Abandon(LeaverAccountId, _endedAt);
        _matchRepository.ClosureSaveFailure = new MatchRepositoryException();
        Action close = () => _matchCloser.CloseWithoutMove(match, LeaverAccountId, _endedAt);
        _ = Record.Exception(close);
        return match;
    }
}
