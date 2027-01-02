using System;

namespace Bastion.Client.Screens;

public sealed class AnswerPause
{
    private const int PauseMilliseconds = 500;

    private readonly TimeProvider _timeProvider;
    private long _startedAt;

    public AnswerPause(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        _timeProvider = timeProvider;
    }

    public static TimeSpan Duration { get; } = TimeSpan.FromMilliseconds(PauseMilliseconds);

    public void Start()
    {
        _startedAt = _timeProvider.GetTimestamp();
    }

    public bool IsOver()
    {
        return _timeProvider.GetElapsedTime(_startedAt) >= Duration;
    }
}
