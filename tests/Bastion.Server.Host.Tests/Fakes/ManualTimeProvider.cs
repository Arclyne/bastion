using System;
using System.Threading;
using System.Threading.Tasks;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class ManualTimeProvider : TimeProvider
{
    private const int TimerWaitSeconds = 5;

    private static readonly TimeSpan _timerWait = TimeSpan.FromSeconds(TimerWaitSeconds);

    private readonly TaskCompletionSource<ManualTimer> _createdTimer =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly DateTimeOffset _utcNow;

    public ManualTimeProvider(DateTimeOffset utcNow)
    {
        _utcNow = utcNow;
    }

    public override DateTimeOffset GetUtcNow()
    {
        return _utcNow;
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(callback, state, (dueTime, period));
        _createdTimer.TrySetResult(timer);
        return timer;
    }

    public Task<ManualTimer> WaitForTimerAsync()
    {
        return _createdTimer.Task.WaitAsync(_timerWait);
    }
}
