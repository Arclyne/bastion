using System;

namespace Bastion.Server.Application.Moderation;

public sealed class ReportRejectedException : Exception
{
    public ReportRejectedException(ReportRejection rejection)
        : this(rejection, 0)
    {
    }

    public ReportRejectedException(ReportRejection rejection, int remainingWaitMinutes)
        : base($"The report was not saved. Rejection={rejection}")
    {
        Rejection = rejection;
        RemainingWaitMinutes = remainingWaitMinutes;
    }

    public ReportRejection Rejection { get; }

    public int RemainingWaitMinutes { get; }
}
