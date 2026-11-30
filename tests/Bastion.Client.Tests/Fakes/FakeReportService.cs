using System;
using Bastion.Contracts.Reports;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeReportService : IReportService
{
    public PlayerReportForm? LastForm { get; private set; }

    public Exception? Failure { get; set; }

    public void ReportPlayer(string? sessionToken, PlayerReportForm? form)
    {
        LastForm = form;
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
