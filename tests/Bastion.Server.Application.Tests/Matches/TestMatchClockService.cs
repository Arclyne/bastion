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

    private readonly FakeMatchRepository _matchRepository = new();
    private readonly FakeMatchEndNotifier _matchEndNotifier = new();
    private readonly MatchClosureStore _closureStore = new();
    private readonly MatchClockService _matchClockService;

    public TestMatchClockService()
    {
        var matchCloser = new MatchCloser(_matchRepository, _matchEndNotifier, _closureStore);
        _matchClockService = new MatchClockService(_matchRepository, matchCloser, new MatchGate(_closureStore));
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
