using Bastion.Client.Networking.Matches;

namespace Bastion.Client.Networking.MatchHistory;

public sealed record HistoryOutcome(HistoryResult Result, EndedMatchReason EndReason, short EloChange);
