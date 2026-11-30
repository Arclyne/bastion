namespace Bastion.Server.Application.Moderation;

public sealed record ReportOutcome
{
    public required int ReportedAccountId { get; init; }

    public required bool IsAccountSanctioned { get; init; }
}
