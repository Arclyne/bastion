using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Contracts.Reports;

namespace Bastion.Client.Networking.Reports;

public sealed class ReportClient : IReportClient
{
    private readonly IServiceChannel<IReportService> _channel;

    public ReportClient(IServiceChannel<IReportService> channel)
    {
        ArgumentNullException.ThrowIfNull(channel);

        _channel = channel;
    }

    public void ReportPlayer(string sessionToken, ReportRequest request)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(request);

        var form = ReportContractTranslator.ToPlayerReportForm(request);
        Action<IReportService> reportPlayer = service => service.ReportPlayer(sessionToken, form);
        try
        {
            _channel.Call(reportPlayer);
        }
        catch (CommunicationException ex)
        {
            throw ToClientException(ex);
        }
        catch (TimeoutException ex)
        {
            throw ToClientException(ex);
        }
    }

    private static Exception ToClientException(Exception cause)
    {
        if (cause is FaultException<ReportRejectedFault> rejected)
        {
            ReportRejection rejection = ReportContractTranslator.ToRejection(rejected.Detail.Reason);
            return new ReportRejectedException(rejection, rejected.Detail.RemainingWaitMinutes, cause);
        }

        return ServiceFailureTranslator.ToClientException(cause);
    }
}
