using System;
using Bastion.Domain.Common;
using Bastion.Domain.Moderation;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Moderation;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakePlayerReportService : IPlayerReportService
{
    private const string NoSanctionKey = "no-sanction";

    public Lookup<Sanction> SanctionAnswer { get; set; } = Lookup.Missing<Sanction>(NoSanctionKey);

    public Exception? Failure { get; set; }

    public SessionAttempt ReceivedAttempt { get; private set; } = FakeConnections.NoSessionAttempt;

    public PlayerReport ReceivedReport { get; private set; } = new()
    {
        ReportedNickname = string.Empty,
        Reason = ReportReason.OffensiveLanguage,
        Description = string.Empty,
    };

    public Lookup<Sanction> ReportPlayer(SessionAttempt attempt, PlayerReport report)
    {
        ReceivedAttempt = attempt;
        ReceivedReport = report;
        FakeFailure.ThrowIfSet(Failure);
        return SanctionAnswer;
    }
}
