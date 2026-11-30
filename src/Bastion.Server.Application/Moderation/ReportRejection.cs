namespace Bastion.Server.Application.Moderation;

public enum ReportRejection
{
    InvalidTarget,
    InvalidReason,
    InvalidDescription,
    Duplicate,
    Throttled,
}
