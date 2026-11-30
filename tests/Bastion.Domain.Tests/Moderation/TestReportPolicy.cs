using System;
using System.Collections.Generic;
using Bastion.Domain.Moderation;
using Xunit;

namespace Bastion.Domain.Tests.Moderation;

public sealed class TestReportPolicy
{
    private const int ReportedId = 9;
    private const int FirstReporterId = 1;
    private const int SecondReporterId = 2;
    private const int ThirdReporterId = 3;
    private const int ExpectedWaitMinutes = 60;

    private static readonly DateTime _now = new DateTime(2026, 11, 30, 18, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void IsValidDescription_MaximumLength_ReturnsTrue()
    {
        string description = new string('a', ReportPolicy.MaximumDescriptionLength);

        bool isValid = ReportPolicy.IsValidDescription(description);

        Assert.True(isValid);
    }

    [Fact]
    public void IsValidDescription_OverMaximumLength_ReturnsFalse()
    {
        string description = new string('a', ReportPolicy.MaximumDescriptionLength + 1);

        bool isValid = ReportPolicy.IsValidDescription(description);

        Assert.False(isValid);
    }

    [Fact]
    public void HasReachedLimit_OneUnderTheLimit_ReturnsFalse()
    {
        List<DateTime> submissions = CreateSubmissions(ReportPolicy.MaximumReportsPerPeriod - 1);

        bool hasReachedLimit = ReportPolicy.HasReachedLimit(submissions);

        Assert.False(hasReachedLimit);
    }

    [Fact]
    public void HasReachedLimit_AtTheLimit_ReturnsTrue()
    {
        List<DateTime> submissions = CreateSubmissions(ReportPolicy.MaximumReportsPerPeriod);

        bool hasReachedLimit = ReportPolicy.HasReachedLimit(submissions);

        Assert.True(hasReachedLimit);
    }

    [Fact]
    public void GetRemainingWaitMinutes_OldestLeavesInAnHour_ReturnsSixty()
    {
        List<DateTime> submissions = CreateSubmissions(ReportPolicy.MaximumReportsPerPeriod);
        submissions[0] = _now - ReportPolicy.ReportLimitPeriod + TimeSpan.FromMinutes(ExpectedWaitMinutes);

        int remainingMinutes = ReportPolicy.GetRemainingWaitMinutes(submissions, _now);

        Assert.Equal(ExpectedWaitMinutes, remainingMinutes);
    }

    [Fact]
    public void IsStrikeReached_ThreeDifferentReporters_ReturnsTrue()
    {
        Report[] reports = [CreateReport(FirstReporterId), CreateReport(SecondReporterId), CreateReport(ThirdReporterId)];

        bool isStrikeReached = ReportPolicy.IsStrikeReached(reports);

        Assert.True(isStrikeReached);
    }

    [Fact]
    public void IsStrikeReached_ThreeReportsFromTwoReporters_ReturnsFalse()
    {
        Report[] reports = [CreateReport(FirstReporterId), CreateReport(FirstReporterId), CreateReport(SecondReporterId)];

        bool isStrikeReached = ReportPolicy.IsStrikeReached(reports);

        Assert.False(isStrikeReached);
    }

    private static List<DateTime> CreateSubmissions(int count)
    {
        var submissions = new List<DateTime>();
        for (int index = 0; index < count; index++)
        {
            submissions.Add(_now.AddMinutes(-index));
        }

        return submissions;
    }

    private static Report CreateReport(int reporterId)
    {
        var submission = new ReportSubmission
        {
            ReporterId = reporterId,
            ReportedId = ReportedId,
            Reason = ReportReason.Cheating,
        };
        return new Report(submission, _now);
    }
}
