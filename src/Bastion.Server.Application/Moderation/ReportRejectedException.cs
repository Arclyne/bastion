using System;

namespace Bastion.Server.Application.Moderation;

public sealed class ReportRejectedException : Exception
{
    private const int NoWaitMinutes = 0;

    public ReportRejectedException(ReportRejection rejection, int remainingWaitMinutes = NoWaitMinutes)
        : base($"The report was not saved. Rejection={rejection}")
    {
        Rejection = rejection;
        RemainingWaitMinutes = remainingWaitMinutes;
    }

    public ReportRejection Rejection { get; }

    public int RemainingWaitMinutes { get; }
}
