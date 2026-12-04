using Bastion.Domain.Matches;

namespace Bastion.Server.Application.Matches.Closure;

public sealed record MatchEnding
{
    public required Match FinishedMatch { get; init; }

    public required MatchClosureKind ClosureKind { get; init; }

    public required int DecidingAccountId { get; init; }
}
