using System;

namespace Bastion.Client.Networking.MatchHistory;

public sealed record MatchPeriod(DateTime StartedAt, DateTime EndedAt)
{
    public TimeSpan Duration => EndedAt - StartedAt;
}
