using System;
using Bastion.Contracts.Reports;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeReportService : IReportService
{
    public Exception? Failure { get; set; }

    public string? ReceivedSessionToken { get; private set; }

    public PlayerReportForm? ReceivedForm { get; private set; }

    public void ReportPlayer(string? sessionToken, PlayerReportForm? form)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedForm = form;
        FakeFailure.ThrowIfSet(Failure);
    }
}
