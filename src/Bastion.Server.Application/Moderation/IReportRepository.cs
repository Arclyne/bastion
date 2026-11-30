using System;
using System.Collections.Generic;
using Bastion.Domain.Moderation;

namespace Bastion.Server.Application.Moderation;

public interface IReportRepository
{
    void Add(Report report);

    bool HasDuplicate(ReportSubmission submission, DateTime unattachedSince);

    IReadOnlyList<DateTime> ListSubmissionTimes(int reporterId, DateTime since);

    IReadOnlyList<Report> ListPending(int reportedId);

    bool IsMatchParticipant(int matchId, int accountId);
}
