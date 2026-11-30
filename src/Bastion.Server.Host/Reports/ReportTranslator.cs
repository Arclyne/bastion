using System;
using System.Collections.Generic;
using Bastion.Contracts.Notifications;
using Bastion.Contracts.Reports;
using Bastion.Domain.Moderation;
using Bastion.Server.Application.Moderation;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Common;
using CoreWCF;

namespace Bastion.Server.Host.Reports;

public static class ReportTranslator
{
    private const ReportReason UnknownReason = (ReportReason)(-1);
    private const ReportRejectionReason NoRejectionReason = (ReportRejectionReason)(-1);

    private static readonly IReadOnlyDictionary<PlayerReportReason, ReportReason> _reasonsByContractReason =
        new Dictionary<PlayerReportReason, ReportReason>
        {
            [PlayerReportReason.OffensiveLanguage] = ReportReason.OffensiveLanguage,
            [PlayerReportReason.Harassment] = ReportReason.Harassment,
            [PlayerReportReason.InappropriateName] = ReportReason.InappropriateName,
            [PlayerReportReason.Cheating] = ReportReason.Cheating,
            [PlayerReportReason.UnsportsmanlikeConduct] = ReportReason.UnsportsmanlikeConduct,
        };

    private static readonly IReadOnlyDictionary<ReportRejection, ReportRejectionReason> _reasonsByRejection =
        new Dictionary<ReportRejection, ReportRejectionReason>
        {
            [ReportRejection.InvalidTarget] = ReportRejectionReason.InvalidTarget,
            [ReportRejection.InvalidReason] = ReportRejectionReason.InvalidReason,
            [ReportRejection.InvalidDescription] = ReportRejectionReason.InvalidDescription,
            [ReportRejection.Duplicate] = ReportRejectionReason.Duplicate,
            [ReportRejection.Throttled] = ReportRejectionReason.Throttled,
        };

    public static PlayerReport RequireReport(PlayerReportForm? form)
    {
        if (form?.ReportedNickname is not string reportedNickname)
        {
            var missingTarget = new ReportRejectedException(ReportRejection.InvalidTarget);
            throw ToFault(missingTarget);
        }

        ReportReason reason = _reasonsByContractReason.GetValueOrDefault(form.Reason, UnknownReason);
        return new PlayerReport
        {
            ReportedNickname = reportedNickname,
            Reason = reason,
            Description = form.Description ?? string.Empty,
            MatchId = form.MatchId,
            IsFromRoom = form.IsFromRoom,
        };
    }

    public static FaultException<ReportRejectedFault> ToFault(ReportRejectedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        ReportRejectionReason reason = _reasonsByRejection.GetValueOrDefault(rejection.Rejection, NoRejectionReason);
        if (reason == NoRejectionReason)
        {
            throw new ArgumentOutOfRangeException(nameof(rejection), rejection.Rejection, "Unsupported report rejection.");
        }

        var fault = new ReportRejectedFault
        {
            Reason = reason,
            RemainingWaitMinutes = rejection.RemainingWaitMinutes,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<ReportRejectedFault> ToFault(GuestAccountException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new ReportRejectedFault
        {
            Reason = ReportRejectionReason.GuestAccount,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static SanctionAppliedNotification ToSanctionAppliedNotification(Sanction sanction, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sanction);

        SanctionAppliedScope scope = sanction.Scope == SanctionScope.Account
            ? SanctionAppliedScope.Account
            : SanctionAppliedScope.Chat;
        return new SanctionAppliedNotification
        {
            Scope = scope,
            EndsAt = sanction.EndsAt,
            OccurredAt = now,
        };
    }
}
