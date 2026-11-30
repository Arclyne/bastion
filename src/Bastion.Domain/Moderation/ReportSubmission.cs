namespace Bastion.Domain.Moderation;

public sealed record ReportSubmission
{
    public required int ReporterId { get; init; }

    public required int ReportedId { get; init; }

    public required ReportReason Reason { get; init; }

    public string? Description { get; init; }

    public int? MatchId { get; init; }

    public int? RoomId { get; init; }

    public bool HasEvidence()
    {
        return MatchId is not null || RoomId is not null;
    }
}
