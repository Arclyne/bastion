using System;
using System.Collections.Generic;
using Bastion.Domain.Common;
using Bastion.Server.Application.Matches;
using Xunit;

namespace Bastion.Server.Application.Tests.Matches;

public sealed class TestMatchClosureStore
{
    private const int UnknownMatchId = 99;

    private static readonly DateTime _nextAttemptAt = new DateTime(2026, 11, 29, 18, 7, 1, DateTimeKind.Utc);
    private static readonly DateTime _laterAttemptAt = new DateTime(2026, 11, 29, 18, 7, 3, DateTimeKind.Utc);
    private static readonly DateTime _beforeNextAttempt = new DateTime(2026, 11, 29, 18, 7, 0, DateTimeKind.Utc);

    private readonly MatchClosureStore _closureStore = new MatchClosureStore();

    [Fact]
    public void Find_KeptClosure_FindsIt()
    {
        PendingMatchClosure pendingClosure = KeepClosure();

        Lookup<PendingMatchClosure> foundClosure = _closureStore.Find(pendingClosure.Ending.FinishedMatch.MatchId);

        Assert.Equal(pendingClosure, foundClosure.GetValue());
    }

    [Fact]
    public void Find_OtherMatch_FindsNothing()
    {
        KeepClosure();

        Lookup<PendingMatchClosure> foundClosure = _closureStore.Find(UnknownMatchId);

        Assert.False(foundClosure.IsFound);
    }

    [Fact]
    public void Keep_SameMatchAgain_ReplacesTheClosure()
    {
        PendingMatchClosure pendingClosure = KeepClosure();
        PendingMatchClosure postponedClosure = pendingClosure with { NextAttemptAt = _laterAttemptAt };

        _closureStore.Keep(postponedClosure);

        Lookup<PendingMatchClosure> foundClosure = _closureStore.Find(pendingClosure.Ending.FinishedMatch.MatchId);
        Assert.Equal(postponedClosure, foundClosure.GetValue());
    }

    [Fact]
    public void ListDue_AttemptReached_ListsTheClosure()
    {
        KeepClosure();

        IReadOnlyList<PendingMatchClosure> dueClosures = _closureStore.ListDue(_nextAttemptAt);

        Assert.Single(dueClosures);
    }

    [Fact]
    public void ListDue_AttemptNotReached_ListsNothing()
    {
        KeepClosure();

        IReadOnlyList<PendingMatchClosure> dueClosures = _closureStore.ListDue(_beforeNextAttempt);

        Assert.Empty(dueClosures);
    }

    [Fact]
    public void Remove_KeptClosure_ForgetsIt()
    {
        PendingMatchClosure pendingClosure = KeepClosure();
        int matchId = pendingClosure.Ending.FinishedMatch.MatchId;

        _closureStore.Remove(matchId);

        Assert.False(_closureStore.Find(matchId).IsFound);
    }

    [Fact]
    public void Keep_NullClosure_ThrowsArgumentNullException()
    {
        PendingMatchClosure? pendingClosure = null;

        Action keep = () => _closureStore.Keep(pendingClosure!);

        Assert.Throws<ArgumentNullException>(keep);
    }

    private PendingMatchClosure KeepClosure()
    {
        PendingMatchClosure pendingClosure = PendingMatchClosureSampleFactory.CreateAbandoned(_nextAttemptAt);
        _closureStore.Keep(pendingClosure);
        return pendingClosure;
    }
}
