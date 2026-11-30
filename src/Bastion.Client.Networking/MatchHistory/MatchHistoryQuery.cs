namespace Bastion.Client.Networking.MatchHistory;

public sealed record MatchHistoryQuery(HistoryModeFilter GameMode, HistoryEndFilter EndReason, int PageIndex);
