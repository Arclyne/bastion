using Bastion.Client.Networking.Matches;

namespace Bastion.Client.Networking.MatchHistory;

public sealed record HistoryOutcome(StandingResult Result, EndedMatchReason EndReason, short EloChange);
