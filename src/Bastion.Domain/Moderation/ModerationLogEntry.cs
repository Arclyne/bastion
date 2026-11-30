using System;

namespace Bastion.Domain.Moderation;

public class ModerationLogEntry
{
    public ModerationLogEntry(ModerationAction action, int affectedAccountId, string detail, DateTime occurredAt)
        : this()
    {
        ArgumentNullException.ThrowIfNull(detail);

        Action = action;
        AffectedAccountId = affectedAccountId;
        Detail = detail;
        OccurredAt = occurredAt;
    }

    private ModerationLogEntry()
    {
        Detail = string.Empty;
    }

    public long ModerationLogId { get; private set; }

    public ModerationAction Action { get; private set; }

    public int AffectedAccountId { get; private set; }

    public string Detail { get; private set; }

    public DateTime OccurredAt { get; private set; }
}
