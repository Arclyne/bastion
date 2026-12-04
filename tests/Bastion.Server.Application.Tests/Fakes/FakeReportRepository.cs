using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Moderation;
using Bastion.Server.Application.Moderation;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeReportRepository : IReportRepository
{
    private readonly List<Report> _reports;
    private readonly List<(int MatchId, int AccountId)> _participations;

    public FakeReportRepository()
    {
        _reports = [];
        _participations = [];
    }

    public IReadOnlyList<Report> Reports => _reports;

    public void AddParticipation(int matchId, int accountId)
    {
        _participations.Add((matchId, accountId));
    }

    public void Add(Report report)
    {
        _reports.Add(report);
    }

    public bool HasDuplicate(ReportSubmission submission, DateTime unattachedSince)
    {
        IEnumerable<Report> samePairReports = _reports.Where(
            report => report.ReporterId == submission.ReporterId && report.ReportedId == submission.ReportedId);
        if (submission.MatchId is not null)
        {
            return samePairReports.Any(report => report.MatchId == submission.MatchId.Value);
        }

        if (submission.RoomId is not null)
        {
            return samePairReports.Any(report => report.RoomId == submission.RoomId.Value);
        }

        return samePairReports.Any(
            report => report.MatchId is null && report.RoomId is null && report.SubmittedAt >= unattachedSince);
    }

    public IReadOnlyList<DateTime> ListSubmissionTimes(int reporterId, DateTime since)
    {
        IEnumerable<DateTime> submissionTimes = _reports
            .Where(report => report.ReporterId == reporterId && report.SubmittedAt >= since)
            .Select(report => report.SubmittedAt);
        return [.. submissionTimes];
    }

    public IReadOnlyList<Report> ListPending(int reportedId)
    {
        IEnumerable<Report> pendingReports = _reports
            .Where(report => report.ReportedId == reportedId && report.Status == ReportStatus.Pending);
        return [.. pendingReports];
    }

    public bool IsMatchParticipant(int matchId, int accountId)
    {
        return _participations.Contains((matchId, accountId));
    }
}
