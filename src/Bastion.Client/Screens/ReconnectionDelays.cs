using System;

namespace Bastion.Client.Screens;

public static class ReconnectionDelays
{
    private static readonly int[] _delaysInSeconds = [1, 2, 4, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 10, 20, 30];

    public static TimeSpan Find(int attemptNumber)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(attemptNumber);

        int delayIndex = Math.Min(attemptNumber, _delaysInSeconds.Length - 1);
        return TimeSpan.FromSeconds(_delaysInSeconds[delayIndex]);
    }
}
