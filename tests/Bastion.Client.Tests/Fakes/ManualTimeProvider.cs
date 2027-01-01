using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TimerSchedule = (System.TimeSpan DueTime, System.TimeSpan Period);

namespace Bastion.Client.Tests.Fakes;

public sealed class ManualTimeProvider : TimeProvider
{
    private readonly Lock _timersLock = new();
    private readonly List<ManualTimer> _timers = [];
    private DateTimeOffset _utcNow;
    private TimeSpan _clockCorrection;

    public ManualTimeProvider(DateTimeOffset utcNow)
    {
        _utcNow = utcNow;
    }

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override DateTimeOffset GetUtcNow()
    {
        return _utcNow + _clockCorrection;
    }

    public override long GetTimestamp()
    {
        return _utcNow.UtcTicks;
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(callback, state);
        timer.Change(dueTime, period);
        lock (_timersLock)
        {
            _timers.Add(timer);
        }

        return timer;
    }

    public void CorrectClock(TimeSpan correction)
    {
        _clockCorrection += correction;
    }

    public void Advance(TimeSpan duration)
    {
        _utcNow += duration;
        IReadOnlyList<ManualTimer> timersToFire = ListTimers();
        foreach (ManualTimer timer in timersToFire)
        {
            timer.Fire();
        }
    }

    public int CountActiveTimers()
    {
        return ListTimers().Count(timer => timer.IsRunning);
    }

    public IReadOnlyList<TimerSchedule> ListActiveSchedules()
    {
        IEnumerable<TimerSchedule> schedules = ListTimers()
            .Where(timer => timer.IsRunning)
            .Select(timer => timer.Schedule);
        return [.. schedules];
    }

    public bool HasUndisposedTimers()
    {
        return ListTimers().Any(timer => !timer.IsDisposed);
    }

    private IReadOnlyList<ManualTimer> ListTimers()
    {
        lock (_timersLock)
        {
            return [.. _timers];
        }
    }

    private sealed class ManualTimer : ITimer
    {
        private readonly TimerCallback _callback;
        private readonly object? _state;
        private bool _isScheduled;
        private bool _isRepeating;

        public ManualTimer(TimerCallback callback, object? state)
        {
            _callback = callback;
            _state = state;
        }

        public bool IsRunning => !IsDisposed && _isScheduled;

        public bool IsDisposed { get; private set; }

        public TimerSchedule Schedule { get; private set; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            if (IsDisposed)
            {
                return false;
            }

            Schedule = (dueTime, period);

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
            IsDisposed = true;
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
