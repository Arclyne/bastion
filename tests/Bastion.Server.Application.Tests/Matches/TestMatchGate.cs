using System;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Closure;
using Xunit;

namespace Bastion.Server.Application.Tests.Matches;

public sealed class TestMatchGate
{
    private const int MatchId = 31;
    private const int Result = 7;

    private static readonly DateTime _nextAttemptAt = new(2026, 11, 29, 18, 7, 1, DateTimeKind.Utc);

    private readonly MatchClosureStore _closureStore = new();
    private readonly MatchGate _matchGate;

    public TestMatchGate()
    {
        _matchGate = new MatchGate(_closureStore);
    }

    [Fact]
    public void Run_Function_ReturnsItsResult()
    {
        Func<int> operation = () => Result;

        int result = _matchGate.Run(MatchId, operation);

        Assert.Equal(Result, result);
    }

    [Fact]
    public void Run_Action_RunsIt()
    {
        bool hasRun = false;
        Action operation = () => hasRun = true;

        _matchGate.Run(MatchId, operation);

        Assert.True(hasRun);
    }

    [Fact]
    public void Run_NullFunction_ThrowsArgumentNullException()
    {
        Func<int>? operation = null;

        Func<object> run = () => _matchGate.Run(MatchId, operation!);

        Assert.Throws<ArgumentNullException>(run);
    }

    [Fact]
    public void Run_Closed_ThrowsMatchRepositoryException()
    {
        Func<int> operation = () => Result;
        _matchGate.Close();

        Func<object> run = () => _matchGate.Run(MatchId, operation);

        Assert.Throws<MatchRepositoryException>(run);
    }

    [Fact]
    public void Run_OpenedAgain_ReturnsItsResult()
    {
        Func<int> operation = () => Result;
        _matchGate.Close();
        _matchGate.Open();

        int result = _matchGate.Run(MatchId, operation);

        Assert.Equal(Result, result);
    }

    [Fact]
    public void IsClosed_NewGate_ReturnsFalse()
    {
        Assert.False(_matchGate.IsClosed);
    }

    [Fact]
    public void Run_PendingClosure_ThrowsMatchClosurePendingException()
    {
        int matchId = KeepPendingClosure();
        Func<int> operation = () => Result;

        Func<object> run = () => _matchGate.Run(matchId, operation);

        Assert.Throws<MatchClosurePendingException>(run);
    }

    [Fact]
    public void HasPendingClosure_KeptClosure_ReturnsTrue()
    {
        int matchId = KeepPendingClosure();

        bool hasPendingClosure = _matchGate.HasPendingClosure(matchId);

        Assert.True(hasPendingClosure);
    }

    [Fact]
    public void HasPendingClosure_NoKeptClosure_ReturnsFalse()
    {
        bool hasPendingClosure = _matchGate.HasPendingClosure(MatchId);

        Assert.False(hasPendingClosure);
    }

    private int KeepPendingClosure()
    {
        PendingMatchClosure pendingClosure = PendingMatchClosureSampleFactory.CreateAbandoned(_nextAttemptAt);
        _closureStore.Keep(pendingClosure);
        return pendingClosure.Ending.FinishedMatch.MatchId;
    }
}
