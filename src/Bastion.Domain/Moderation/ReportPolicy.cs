using System;
using System.Collections.Generic;
using System.Linq;

namespace Bastion.Domain.Moderation;

public static class ReportPolicy
{
    public const int MaximumDescriptionLength = 500;
    public const int MaximumReportsPerPeriod = 5;
    public const int StrikeReporterCount = 3;

    public static readonly TimeSpan ReportLimitPeriod = TimeSpan.FromHours(24);
    public static readonly TimeSpan UnattachedDuplicatePeriod = TimeSpan.FromHours(24);

    public static bool IsValidDescription(string description)
    {
        ArgumentNullException.ThrowIfNull(description);

        return description.Length <= MaximumDescriptionLength;
    }

    public static bool HasReachedLimit(IReadOnlyCollection<DateTime> recentSubmissions)
    {
        ArgumentNullException.ThrowIfNull(recentSubmissions);

        return recentSubmissions.Count >= MaximumReportsPerPeriod;
    }

    public static int GetRemainingWaitMinutes(IReadOnlyCollection<DateTime> recentSubmissions, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(recentSubmissions);

        if (!HasReachedLimit(recentSubmissions))
        {
            return 0;
        }

        DateTime oldestCountedSubmission = recentSubmissions
            .OrderByDescending(submittedAt => submittedAt)
            .ElementAt(MaximumReportsPerPeriod - 1);
        TimeSpan remainingWait = oldestCountedSubmission + ReportLimitPeriod - now;
        double roundedUpMinutes = Math.Ceiling(remainingWait.TotalMinutes);
        int remainingMinutes = (int)roundedUpMinutes;
        return Math.Max(remainingMinutes, 1);
    }

    public static bool IsStrikeReached(IEnumerable<Report> pendingReports)
    {
        ArgumentNullException.ThrowIfNull(pendingReports);

        int reporterCount = pendingReports
            .Select(report => report.ReporterId)
            .Distinct()
            .Count();
        return reporterCount >= StrikeReporterCount;
    }
}
