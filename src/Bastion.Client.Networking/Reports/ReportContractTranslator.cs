using System;
using System.Collections.Generic;
using Bastion.Contracts.Reports;

namespace Bastion.Client.Networking.Reports;

public static class ReportContractTranslator
{
    private const ReportRejection NoRejection = (ReportRejection)(-1);
    private const PlayerReportReason NoReason = (PlayerReportReason)(-1);

    private static readonly IReadOnlyDictionary<ReportedConduct, PlayerReportReason> _reasonsByConduct =
        new Dictionary<ReportedConduct, PlayerReportReason>
        {
            [ReportedConduct.OffensiveLanguage] = PlayerReportReason.OffensiveLanguage,
            [ReportedConduct.Harassment] = PlayerReportReason.Harassment,
            [ReportedConduct.InappropriateName] = PlayerReportReason.InappropriateName,
            [ReportedConduct.Cheating] = PlayerReportReason.Cheating,
            [ReportedConduct.UnsportsmanlikeConduct] = PlayerReportReason.UnsportsmanlikeConduct,
        };

    private static readonly IReadOnlyDictionary<ReportRejectionReason, ReportRejection> _rejectionsByReason =
        new Dictionary<ReportRejectionReason, ReportRejection>
        {
            [ReportRejectionReason.GuestAccount] = ReportRejection.GuestAccount,
            [ReportRejectionReason.InvalidTarget] = ReportRejection.InvalidTarget,
            [ReportRejectionReason.InvalidReason] = ReportRejection.InvalidReason,
            [ReportRejectionReason.InvalidDescription] = ReportRejection.InvalidDescription,
            [ReportRejectionReason.Duplicate] = ReportRejection.Duplicate,
            [ReportRejectionReason.Throttled] = ReportRejection.Throttled,
        };

    public static PlayerReportForm ToPlayerReportForm(ReportRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        PlayerReportReason reason = _reasonsByConduct.GetValueOrDefault(request.Conduct, NoReason);
        if (reason == NoReason)
        {
            throw new ArgumentOutOfRangeException(nameof(request), request.Conduct, "Unsupported reported conduct.");
        }

        return new PlayerReportForm
        {
            ReportedNickname = request.ReportedNickname,
            Reason = reason,
            Description = request.Description,
            MatchId = request.MatchId,
            IsFromRoom = request.IsFromRoom,
        };
    }

    public static ReportRejection ToRejection(ReportRejectionReason reason)
    {
        ReportRejection rejection = _rejectionsByReason.GetValueOrDefault(reason, NoRejection);
        if (rejection == NoRejection)
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported report rejection.");
        }

        return rejection;
    }
}
