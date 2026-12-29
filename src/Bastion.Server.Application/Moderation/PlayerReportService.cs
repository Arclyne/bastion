using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;
using Bastion.Domain.Moderation;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Application.Moderation;

/// <inheritdoc/>
public sealed class PlayerReportService : IPlayerReportService
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(PlayerReportService));

    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionVerifier _sessionVerifier;
    private readonly IRoomKeeper _roomKeeper;

    public PlayerReportService(IUnitOfWork unitOfWork, ISessionVerifier sessionVerifier, IRoomKeeper roomKeeper)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(roomKeeper);

        _unitOfWork = unitOfWork;
        _sessionVerifier = sessionVerifier;
        _roomKeeper = roomKeeper;
    }

    /// <inheritdoc/>
    public Lookup<Sanction> ReportPlayer(SessionAttempt attempt, PlayerReport report)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(report);

        ConnectedPlayer reporter = _sessionVerifier.VerifyRegistered(attempt.SessionToken, attempt.OccurredAt);
        RequireValidForm(report, attempt.Connection, reporter.AccountId);
        Account reported = FindReportedAccount(report.ReportedNickname, attempt.Connection, reporter.AccountId);
        ReportSubmission submission = CreateSubmission(reporter.AccountId, reported.AccountId, report);
        var appliedSanction = Lookup.Missing<Sanction>($"AccountId={reported.AccountId}");
        Action saveReport = () => appliedSanction = SaveReport(submission, attempt.OccurredAt);
        _unitOfWork.RunInTransaction(saveReport);
        _logger.Info(
            $"Report saved. ReporterId={submission.ReporterId}; ReportedId={submission.ReportedId}; " +
            $"Reason={submission.Reason}; HasEvidence={submission.HasEvidence()}");
        return appliedSanction;
    }

    private static void RequireValidForm(PlayerReport report, ClientConnection connection, int reporterId)
    {
        if (!Enum.IsDefined(report.Reason))
        {
            ReportDiscrepancy(ReportRejection.InvalidReason, connection, reporterId);
            throw new ReportRejectedException(ReportRejection.InvalidReason);
        }

        if (!ReportPolicy.IsValidDescription(report.Description))
        {
            ReportDiscrepancy(ReportRejection.InvalidDescription, connection, reporterId);
            throw new ReportRejectedException(ReportRejection.InvalidDescription);
        }
    }

    private static void ReportDiscrepancy(ReportRejection rejection, ClientConnection connection, int reporterId)
    {
        _logger.Warn(
            $"A report that the client should have rejected reached the server. ReporterId={reporterId}; " +
            $"Rejection={rejection}; ClientVersion={connection.ClientVersion}; IpAddress={connection.IpAddress}");
    }

    private Account FindReportedAccount(string nickname, ClientConnection connection, int reporterId)
    {
        Lookup<Account> foundAccount = _unitOfWork.Accounts.FindByNickname(nickname);
        if (!foundAccount.IsFound)
        {
            throw new ReportRejectedException(ReportRejection.InvalidTarget);
        }

        Account reported = foundAccount.GetValue();
        if (reported.AccountStatus == AccountStatus.Deleted)
        {
            throw new ReportRejectedException(ReportRejection.InvalidTarget);
        }

        if (reported.AccountId == reporterId)
        {
            ReportDiscrepancy(ReportRejection.InvalidTarget, connection, reporterId);
            throw new ReportRejectedException(ReportRejection.InvalidTarget);
        }

        return reported;
    }

    private ReportSubmission CreateSubmission(int reporterId, int reportedId, PlayerReport report)
    {
        string trimmedDescription = report.Description.Trim();
        var submission = new ReportSubmission
        {
            ReporterId = reporterId,
            ReportedId = reportedId,
            Reason = report.Reason,
            Description = trimmedDescription.Length > 0 ? trimmedDescription : null,
        };
        if (report.MatchId is not null)
        {
            RequireSharedMatch(report.MatchId.Value, reporterId, reportedId);
            return submission with { MatchId = report.MatchId.Value };
        }

        if (report.IsFromRoom)
        {
            int roomId = FindSharedRoomId(reporterId, reportedId);
            return submission with { RoomId = roomId };
        }

        return submission;
    }

    private void RequireSharedMatch(int matchId, int reporterId, int reportedId)
    {
        bool isSharedMatch = _unitOfWork.Reports.IsMatchParticipant(matchId, reporterId)
            && _unitOfWork.Reports.IsMatchParticipant(matchId, reportedId);
        if (!isSharedMatch)
        {
            throw new ReportRejectedException(ReportRejection.InvalidTarget);
        }
    }

    private int FindSharedRoomId(int reporterId, int reportedId)
    {
        Lookup<RoomSnapshot> foundRoom = _roomKeeper.FindRoomOf(reporterId);
        if (!foundRoom.IsFound)
        {
            throw new ReportRejectedException(ReportRejection.InvalidTarget);
        }

        RoomSnapshot room = foundRoom.GetValue();
        bool isReportedInRoom = room.Members.Any(member => member.AccountId == reportedId);
        if (!isReportedInRoom)
        {
            throw new ReportRejectedException(ReportRejection.InvalidTarget);
        }

        return room.Identity.RoomId;
    }

    private Lookup<Sanction> SaveReport(ReportSubmission submission, DateTime now)
    {
        _unitOfWork.Accounts.LockForUpdate(submission.ReportedId);
        RequireNotDuplicate(submission, now);
        RequireUnderLimit(submission.ReporterId, now);
        var report = new Report(submission, now);
        _unitOfWork.Reports.Add(report);
        _unitOfWork.SaveChanges();
        Account reported = _unitOfWork.Accounts.FindById(submission.ReportedId).GetValue();
        if (reported.AccountStatus == AccountStatus.Banned)
        {
            return Lookup.Missing<Sanction>($"AccountId={reported.AccountId}");
        }

        IReadOnlyList<Report> pendingReports = _unitOfWork.Reports.ListPending(reported.AccountId);
        if (!ReportPolicy.IsStrikeReached(pendingReports))
        {
            return Lookup.Missing<Sanction>($"AccountId={reported.AccountId}");
        }

        Sanction sanction = ApplyStrike(reported, pendingReports, now);
        return Lookup.Found(sanction);
    }

    private void RequireNotDuplicate(ReportSubmission submission, DateTime now)
    {
        DateTime unattachedSince = now - ReportPolicy.UnattachedDuplicatePeriod;
        if (_unitOfWork.Reports.HasDuplicate(submission, unattachedSince))
        {
            throw new ReportRejectedException(ReportRejection.Duplicate);
        }
    }

    private void RequireUnderLimit(int reporterId, DateTime now)
    {
        DateTime periodStart = now - ReportPolicy.ReportLimitPeriod;
        IReadOnlyList<DateTime> recentSubmissions = _unitOfWork.Reports.ListSubmissionTimes(reporterId, periodStart);
        if (ReportPolicy.HasReachedLimit(recentSubmissions))
        {
            int remainingMinutes = ReportPolicy.GetRemainingWaitMinutes(recentSubmissions, now);
            throw new ReportRejectedException(ReportRejection.Throttled, remainingMinutes);
        }
    }

    private Sanction ApplyStrike(Account reported, IReadOnlyList<Report> pendingReports, DateTime now)
    {
        int receivedSanctionCount = _unitOfWork.Sanctions.CountReceived(reported.AccountId);
        int strikeNumber = StrikePolicy.GetStrikeNumber(receivedSanctionCount);
        var sanction = Sanction.ForStrike(reported.AccountId, strikeNumber, now);
        _unitOfWork.Sanctions.Add(sanction);
        _unitOfWork.SaveChanges();
        reported.ApplySanction(sanction);
        if (sanction.Scope == SanctionScope.Account)
        {
            CloseOpenSessions(reported.AccountId, now);
        }

        foreach (Report pendingReport in pendingReports)
        {
            pendingReport.Attend(sanction.SanctionId);
        }

        string reportIds = string.Join(',', pendingReports.Select(pendingReport => pendingReport.ReportId));
        string detail = $"Strike={strikeNumber}; SanctionId={sanction.SanctionId}; ReportIds={reportIds}";
        var logEntry = new ModerationLogEntry(ModerationAction.SanctionApplied, reported.AccountId, detail, now);
        _unitOfWork.ModerationLogs.Add(logEntry);
        _unitOfWork.SaveChanges();
        _logger.Info($"Strike applied. AccountId={reported.AccountId}; {detail}; Scope={sanction.Scope}");
        return sanction;
    }

    private void CloseOpenSessions(int accountId, DateTime now)
    {
        IReadOnlyList<Session> openSessions = _unitOfWork.Sessions.ListOpen(accountId);
        IEnumerable<Session> activeSessions = openSessions.Where(session => session.IsActiveAt(now));
        foreach (Session session in activeSessions)
        {
            session.Close(SessionCloseReason.Sanction, now);
        }
    }
}
