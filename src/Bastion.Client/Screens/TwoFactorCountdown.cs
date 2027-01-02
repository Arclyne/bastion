using System;
using System.Globalization;
using System.Threading;
using Bastion.Client.Localization;
using Bastion.Domain.Accounts;

namespace Bastion.Client.Screens;

public sealed class TwoFactorCountdown : IDisposable
{
    private const int TickSeconds = 1;
    private const string TimeFormat = @"m\:ss";

    private readonly TimeProvider _timeProvider;
    private readonly SynchronizationContext? _uiContext;
    private readonly ITimer _timer;
    private long _startedAt;
    private bool _isRunning;

    public TwoFactorCountdown(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        _timeProvider = timeProvider;
        _uiContext = SynchronizationContext.Current;
        _timer = timeProvider.CreateTimer(
            HandleTimerTick,
            state: null,
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan);
    }

    public static TimeSpan Tick { get; } = TimeSpan.FromSeconds(TickSeconds);

    public event EventHandler? Ticked;

    public void Start()
    {
        _startedAt = _timeProvider.GetTimestamp();
        _isRunning = true;
        _timer.Change(Tick, Tick);
    }

    public void Stop()
    {
        _isRunning = false;
        _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public void Refresh()
    {
        if (_isRunning)
        {
            Ticked?.Invoke(this, EventArgs.Empty);
        }
    }

    public TimeSpan MeasureTimeLeft()
    {
        TimeSpan elapsedTime = _timeProvider.GetElapsedTime(_startedAt);
        TimeSpan timeLeft = VerificationCodePolicy.TwoFactorValidity - elapsedTime;
        return timeLeft > TimeSpan.Zero ? timeLeft : TimeSpan.Zero;
    }

    public string DescribeTimeLeft()
    {
        TimeSpan timeLeft = MeasureTimeLeft();
        double roundedUpSeconds = Math.Ceiling(timeLeft.TotalSeconds);
        var shownTime = TimeSpan.FromSeconds(roundedUpSeconds);
        string timeText = shownTime.ToString(TimeFormat, CultureInfo.InvariantCulture);
        return string.Format(CultureInfo.CurrentCulture, Strings.LoginCodeTimeLeftFormat, timeText);
    }

    public void Dispose()
    {
        Stop();
        _timer.Dispose();
    }

    private void HandleTimerTick(object? state)
    {
        UiThread.Run(_uiContext, Refresh);
    }
}
