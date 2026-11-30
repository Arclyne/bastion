using Bastion.Domain.Moderation;

namespace Bastion.Server.Application.Moderation;

public sealed record PlayerReport
{
    public required string ReportedNickname { get; init; }

    public required ReportReason Reason { get; init; }

    public required string Description { get; init; }

    public int? MatchId { get; init; }

    public bool IsFromRoom { get; init; }
}
