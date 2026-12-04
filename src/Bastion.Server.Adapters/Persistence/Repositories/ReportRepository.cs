using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Moderation;
using Bastion.Server.Application.Moderation;
using Microsoft.EntityFrameworkCore;

namespace Bastion.Server.Adapters.Persistence.Repositories;

public sealed class ReportRepository : IReportRepository
{
    private readonly BastionDbContext _context;

    public ReportRepository(BastionDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public void Add(Report report)
    {
        ArgumentNullException.ThrowIfNull(report);

        _context.Reports.Add(report);
    }

    public bool HasDuplicate(ReportSubmission submission, DateTime unattachedSince)
    {
        ArgumentNullException.ThrowIfNull(submission);

        IQueryable<Report> samePairReports = _context.Reports
            .Where(report => report.ReporterId == submission.ReporterId)
            .Where(report => report.ReportedId == submission.ReportedId);
        if (submission.MatchId is not null)
        {
            return samePairReports.Any(report => report.MatchId == submission.MatchId.Value);
        }

        if (submission.RoomId is not null)
        {
            return samePairReports.Any(report => report.RoomId == submission.RoomId.Value);
        }

        return samePairReports
            .Where(report => report.MatchId == null && report.RoomId == null)
            .Any(report => report.SubmittedAt >= unattachedSince);
    }

    public IReadOnlyList<DateTime> ListSubmissionTimes(int reporterId, DateTime since)
    {
        IQueryable<DateTime> submissionTimes = _context.Reports
            .Where(report => report.ReporterId == reporterId)
            .Where(report => report.SubmittedAt >= since)
            .Select(report => report.SubmittedAt);
        return [.. submissionTimes];
    }

    public IReadOnlyList<Report> ListPending(int reportedId)
    {
        IQueryable<Report> pendingReports = _context.Reports
            .Where(report => report.ReportedId == reportedId)
            .Where(report => report.Status == ReportStatus.Pending);
        return [.. pendingReports];
    }

    public bool IsMatchParticipant(int matchId, int accountId)
    {
        return _context.Participations
            .AsNoTracking()
            .Any(participation => participation.MatchId == matchId && participation.AccountId == accountId);
    }
}
