using System;

namespace Bastion.Client.Screens.Matches;

public sealed class BoardInputGate
{
    private const int PauseMilliseconds = 500;

    private readonly TimeProvider _timeProvider;
    private long? _coveredAt;

    public BoardInputGate(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        _timeProvider = timeProvider;
    }

    public static TimeSpan PauseAfterDialog { get; } = TimeSpan.FromMilliseconds(PauseMilliseconds);

    public void TrackDialogs(bool isDialogOpen)
    {
        if (isDialogOpen)
        {
            _coveredAt = _timeProvider.GetTimestamp();
        }
    }

    public bool CanReachBoard()
    {
        return _coveredAt is null || _timeProvider.GetElapsedTime(_coveredAt.Value) >= PauseAfterDialog;
    }
}
