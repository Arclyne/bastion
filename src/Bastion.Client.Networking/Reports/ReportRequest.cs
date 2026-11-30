namespace Bastion.Client.Networking.Reports;

public sealed record ReportRequest
{
    public required string ReportedNickname { get; init; }

    public required ReportedConduct Conduct { get; init; }

    public required string Description { get; init; }

    public int? MatchId { get; init; }

    public bool IsFromRoom { get; init; }
}
