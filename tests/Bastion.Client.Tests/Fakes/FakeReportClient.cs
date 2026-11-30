using System;
using System.Collections.Generic;
using Bastion.Client.Networking.Reports;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeReportClient : IReportClient
{
    public FakeReportClient()
    {
        Requests = [];
    }

    public List<ReportRequest> Requests { get; }

    public Exception? Failure { get; set; }

    public void ReportPlayer(string sessionToken, ReportRequest request)
    {
        Requests.Add(request);
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
