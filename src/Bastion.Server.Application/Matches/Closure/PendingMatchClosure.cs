using System;

namespace Bastion.Server.Application.Matches.Closure;

public sealed record PendingMatchClosure
{
    public required MatchEnding Ending { get; init; }

    public required string IncidentId { get; init; }

    public required int FailedAttemptCount { get; init; }

    public required DateTime NextAttemptAt { get; init; }
}
