using Bastion.Client.Networking.Matches.Closure;

namespace Bastion.Client.Networking.MatchHistory;

public sealed record HistoryOutcome
{
    public required HistoryResult Result { get; init; }

    public required EndedMatchReason EndReason { get; init; }

    public required bool HasEloChange { get; init; }

    public required short EloChange { get; init; }
}
