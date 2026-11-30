using System;

namespace Bastion.Client.Networking.Reports;

public sealed class ReportRejectedException : Exception
{
    public ReportRejectedException(ReportRejection rejection, int remainingWaitMinutes, Exception innerException)
        : base($"The report was rejected. Rejection={rejection}", innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);

        Rejection = rejection;
        RemainingWaitMinutes = remainingWaitMinutes;
    }

    public ReportRejection Rejection { get; }

    public int RemainingWaitMinutes { get; }
}
