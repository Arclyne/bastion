using System;

namespace Bastion.Domain.Moderation;

public class Report
{
    public Report(ReportSubmission submission, DateTime submittedAt)
        : this()
    {
        ArgumentNullException.ThrowIfNull(submission);

        ReporterId = submission.ReporterId;
        ReportedId = submission.ReportedId;
        Reason = submission.Reason;
        Description = submission.Description;
        MatchId = submission.MatchId;
        RoomId = submission.RoomId;
        SubmittedAt = submittedAt;
        Status = ReportStatus.Pending;
    }

    private Report()
    {
    }

    public int ReportId { get; private set; }

    public int ReporterId { get; private set; }

    public int ReportedId { get; private set; }

    public ReportReason Reason { get; private set; }

    public string? Description { get; private set; }

    public int? MatchId { get; private set; }

    public int? RoomId { get; private set; }

    public DateTime SubmittedAt { get; private set; }

    public ReportStatus Status { get; private set; }

    public int? SanctionId { get; private set; }

    public void Attend(int sanctionId)
    {
        if (Status != ReportStatus.Pending)
        {
            throw new InvalidOperationException("Only a pending report can be attended.");
        }

        Status = ReportStatus.Attended;
        SanctionId = sanctionId;
    }
}
