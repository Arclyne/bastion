using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Bastion.Client.Tests.Fakes;

public sealed class ManualTimeProvider : TimeProvider
{
    private readonly List<ManualTimer> _timers;
    private DateTimeOffset _utcNow;

    public ManualTimeProvider(DateTimeOffset utcNow)
    {
        _timers = [];
        _utcNow = utcNow;
    }

    public override DateTimeOffset GetUtcNow()
    {
        return _utcNow;
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(callback, state);
        timer.Change(dueTime, period);
        _timers.Add(timer);
        return timer;
    }

    public void Advance(TimeSpan duration)
    {
        _utcNow += duration;
        List<ManualTimer> timersToFire = [.. _timers];
        foreach (ManualTimer timer in timersToFire)
        {
            timer.Fire();
        }
    }

    public int CountActiveTimers()
    {
        return _timers.Count(timer => timer.IsRunning);
    }

    private sealed class ManualTimer : ITimer
    {
        private readonly TimerCallback _callback;
        private readonly object? _state;
        private bool _isDisposed;
        private bool _isScheduled;
        private bool _isRepeating;

        public ManualTimer(TimerCallback callback, object? state)
        {
            _callback = callback;
            _state = state;
        }

        public bool IsRunning => !_isDisposed && _isScheduled;

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            if (_isDisposed)
            {
                return false;
            }

            _isScheduled = dueTime != Timeout.InfiniteTimeSpan;
            _isRepeating = period != Timeout.InfiniteTimeSpan;
            return true;
        }

        public void Fire()
        {
            if (!IsRunning)
            {
                return;
            }

            _isScheduled = _isRepeating;
            _callback(_state);
        }

        public void Dispose()
        {
            _isDisposed = true;
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
