namespace Bastion.Client.Networking.Reports;

public interface IReportClient
{
    void ReportPlayer(string sessionToken, ReportRequest request);
}
