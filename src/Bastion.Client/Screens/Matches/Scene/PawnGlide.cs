using System;
using System.Collections.Generic;
using Bastion.Domain.Matches;
using Microsoft.Xna.Framework;

namespace Bastion.Client.Screens.Matches.Scene;

public sealed class PawnGlide
{
    private const int DurationMilliseconds = 250;

    private readonly TimeProvider _timeProvider;
    private readonly Dictionary<PawnSymbol, GlideLeg> _legsBySymbol = [];

    public PawnGlide(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        _timeProvider = timeProvider;
    }

    public static TimeSpan Duration { get; } = TimeSpan.FromMilliseconds(DurationMilliseconds);

    public void Reset()
    {
        _legsBySymbol.Clear();
    }

    public Vector3 Locate(PawnSymbol symbol, Vector3 destination)
    {
        bool isKnownPawn = _legsBySymbol.TryGetValue(symbol, out GlideLeg leg);
        if (!isKnownPawn)
        {
            leg = new GlideLeg(destination, destination, _timeProvider.GetTimestamp());
        }
        else if (leg.Destination != destination)
        {
            leg = new GlideLeg(FindPosition(leg), destination, _timeProvider.GetTimestamp());
        }

        _legsBySymbol[symbol] = leg;
        return FindPosition(leg);
    }

    private Vector3 FindPosition(GlideLeg leg)
    {
        TimeSpan elapsed = _timeProvider.GetElapsedTime(leg.StartTimestamp);
        double progress = Math.Min(elapsed / Duration, 1);
        return Vector3.SmoothStep(leg.Origin, leg.Destination, (float)progress);
    }
}
