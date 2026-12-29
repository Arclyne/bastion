using System;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Tests.Fakes;
using Xunit;

namespace Bastion.Server.Application.Tests.Common;

public sealed class TestConcurrentChangeRetry
{
    private const int OneClash = 1;
    private const int TwoClashes = 2;
    private const int OneRun = 1;
    private const int TwoRuns = 2;
    private const int NoDiscards = 0;
    private const int OneDiscard = 1;

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly ConcurrentChangeRetry _changeRetry;
    private int _clashCount;
    private int _runCount;

    public TestConcurrentChangeRetry()
    {
        _changeRetry = new ConcurrentChangeRetry(_unitOfWork);
    }

    [Fact]
    public void Run_NoClash_RunsOnce()
    {
        int runCount = _changeRetry.Run(CountRun);

        Assert.Equal(OneRun, runCount);
    }

    [Fact]
    public void Run_NoClash_DiscardsNothing()
    {
        _changeRetry.Run(CountRun);

        Assert.Equal(NoDiscards, _unitOfWork.DiscardCount);
    }

    [Fact]
    public void Run_OneClash_ReturnsTheSecondResult()
    {
        _clashCount = OneClash;

        int runCount = _changeRetry.Run(CountRun);

        Assert.Equal(TwoRuns, runCount);
    }

    [Fact]
    public void Run_OneClash_DiscardsTheStaleChanges()
    {
        _clashCount = OneClash;

        _changeRetry.Run(CountRun);

        Assert.Equal(OneDiscard, _unitOfWork.DiscardCount);
    }

    [Fact]
    public void Run_TwoClashes_ThrowsConcurrentChangeException()
    {
        _clashCount = TwoClashes;

        Action run = () => _changeRetry.Run(CountRun);

        Assert.Throws<ConcurrentChangeException>(run);
    }

    [Fact]
    public void Run_OtherFailure_RunsOnce()
    {
        Action run = () => _changeRetry.Run(FailRun);

        _ = Record.Exception(run);

        Assert.Equal(OneRun, _runCount);
    }

    private int CountRun()
    {
        _runCount++;
        if (_runCount <= _clashCount)
        {
            throw new ConcurrentChangeException();
        }

        return _runCount;
    }

    private int FailRun()
    {
        _runCount++;
        throw new InvalidOperationException();
    }
}
