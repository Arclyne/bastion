using System;
using Bastion.Client.Screens.Matches;
using Bastion.Client.Tests.Fakes;
using Xunit;

namespace Bastion.Client.Tests.Screens.Matches;

public sealed class TestBoardInputGate
{
    private static readonly DateTimeOffset _startedAt = new(2026, 11, 15, 18, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan _oneMillisecond = TimeSpan.FromMilliseconds(1);

    private readonly ManualTimeProvider _timeProvider = new(_startedAt);
    private readonly BoardInputGate _gate;

    public TestBoardInputGate()
    {
        _gate = new BoardInputGate(_timeProvider);
    }

    [Fact]
    public void CanReachBoard_NoDialogYet_ReturnsTrue()
    {
        _gate.TrackDialogs(isDialogOpen: false);

        Assert.True(_gate.CanReachBoard());
    }

    [Fact]
    public void CanReachBoard_DialogOpen_ReturnsFalse()
    {
        _gate.TrackDialogs(isDialogOpen: true);

        Assert.False(_gate.CanReachBoard());
    }

    [Fact]
    public void CanReachBoard_DialogJustClosed_ReturnsFalse()
    {
        TimeSpan almostWholePause = BoardInputGate.PauseAfterDialog - _oneMillisecond;
        _gate.TrackDialogs(isDialogOpen: true);
        _timeProvider.Advance(almostWholePause);

        _gate.TrackDialogs(isDialogOpen: false);

        Assert.False(_gate.CanReachBoard());
    }

    [Fact]
    public void CanReachBoard_PauseOver_ReturnsTrue()
    {
        _gate.TrackDialogs(isDialogOpen: true);
        _timeProvider.Advance(BoardInputGate.PauseAfterDialog);

        _gate.TrackDialogs(isDialogOpen: false);

        Assert.True(_gate.CanReachBoard());
    }
}
