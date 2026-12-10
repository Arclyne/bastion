using System;
using System.Threading;
using System.Threading.Tasks;
using TimerSchedule = (System.TimeSpan DueTime, System.TimeSpan Period);

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class ManualTimer : ITimer
{
    private readonly TimerCallback _callback;
    private readonly object? _state;

    public ManualTimer(TimerCallback callback, object? state, TimerSchedule schedule)
    {
        _callback = callback;
        _state = state;
        Schedule = schedule;
    }

    public TimerSchedule Schedule { get; private set; }

    public bool IsDisposed { get; private set; }

    public bool Change(TimeSpan dueTime, TimeSpan period)
    {
        Schedule = (dueTime, period);
        return true;
    }

    public void Fire()
    {
        _callback(_state);
    }

    public void Dispose()
    {
        IsDisposed = true;
    }

    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }
}
