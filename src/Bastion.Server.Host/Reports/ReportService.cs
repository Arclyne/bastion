using System;
using System.Data.Common;
using Bastion.Contracts.Reports;
using Bastion.Domain.Common;
using Bastion.Domain.Moderation;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Abandonment;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Moderation;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Common;
using Bastion.Server.Host.Sessions;
using CoreWCF;
using log4net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Bastion.Server.Host.Reports;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class ReportService : IReportService
{
    private const string ServerFailureReason = "The server could not save the report.";
    private const string IncidentIdFormat = "N";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(ReportService));

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IRoomKeeper _roomKeeper;
    private readonly IMatchmakingPool _matchmakingPool;
    private readonly ISanctionNotifier _sanctionNotifier;
    private readonly TimeProvider _timeProvider;

    public ReportService(
        IServiceScopeFactory scopeFactory,
        IRoomKeeper roomKeeper,
        IMatchmakingPool matchmakingPool,
        ISanctionNotifier sanctionNotifier,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(roomKeeper);
        ArgumentNullException.ThrowIfNull(matchmakingPool);
        ArgumentNullException.ThrowIfNull(sanctionNotifier);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _scopeFactory = scopeFactory;
        _roomKeeper = roomKeeper;
        _matchmakingPool = matchmakingPool;
        _sanctionNotifier = sanctionNotifier;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public void ReportPlayer(string? sessionToken, PlayerReportForm? form)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        PlayerReport report = ReportTranslator.RequireReport(form);
        string ipAddress = CallerAddress.GetCurrent();
        var attempt = SessionTranslator.ToSessionAttempt(token, ipAddress, GetUtcNow());
        Lookup<Sanction> appliedSanction = SaveReport(attempt, report);
        if (!appliedSanction.IsFound)
        {
            return;
        }

        Sanction sanction = appliedSanction.GetValue();
        if (sanction.Scope == SanctionScope.Account)
        {
            TakeOutOfPlay(sanction.AccountId, attempt.OccurredAt);
        }

        _sanctionNotifier.NotifySanctionApplied(sanction);
    }

    private Lookup<Sanction> SaveReport(SessionAttempt attempt, PlayerReport report)
    {
        try
        {
            return SaveReportInRequestScope(attempt, report);
        }
        catch (InvalidSessionException ex)
        {
            throw SessionTranslator.ToFault(ex);
        }
        catch (GuestAccountException ex)
        {
            _logger.Warn(
                $"A guest account tried to report a player; the client should not offer it. " +
                $"ClientVersion={attempt.Connection.ClientVersion}; IpAddress={attempt.Connection.IpAddress}");
            throw ReportTranslator.ToFault(ex);
        }
        catch (ReportRejectedException ex)
        {
            throw ReportTranslator.ToFault(ex);
        }
        catch (DbUpdateException ex)
        {
            throw ReportServerFailure(ex);
        }
        catch (DbException ex)
        {
            throw ReportServerFailure(ex);
        }
    }

    private Lookup<Sanction> SaveReportInRequestScope(SessionAttempt attempt, PlayerReport report)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IPlayerReportService reports = scope.ServiceProvider.GetRequiredService<IPlayerReportService>();
        return reports.ReportPlayer(attempt, report);
    }

    private void TakeOutOfPlay(int accountId, DateTime now)
    {
        if (_matchmakingPool.TryRemove(accountId))
        {
            _logger.Info($"Match search ended because the account was sanctioned. AccountId={accountId}");
        }

        RemoveFromRoom(accountId, now);
        AbandonOngoingMatch(accountId, now);
    }

    private void RemoveFromRoom(int accountId, DateTime now)
    {
        try
        {
            _roomKeeper.Leave(accountId, now);
        }
        catch (DbUpdateException ex)
        {
            LogRemovalFailure(accountId, ex);
        }
        catch (DbException ex)
        {
            LogRemovalFailure(accountId, ex);
        }
    }

    private static void LogRemovalFailure(int accountId, Exception cause)
    {
        var incidentGuid = Guid.NewGuid();
        string incidentId = incidentGuid.ToString(IncidentIdFormat);
        _logger.Error(
            $"The sanctioned player could not be removed from the room; the sanction stays. " +
            $"AccountId={accountId}; IncidentId={incidentId}",
            cause);
    }

    private void AbandonOngoingMatch(int accountId, DateTime now)
    {
        try
        {
            using IServiceScope scope = _scopeFactory.CreateScope();
            IMatchAbandonmentService abandonmentService =
                scope.ServiceProvider.GetRequiredService<IMatchAbandonmentService>();
            abandonmentService.AbandonForSanction(accountId, now);
        }
        catch (MatchClosurePendingException ex)
        {
            _logger.Warn(
                $"The match of the sanctioned player ended, but its closure is tried again. AccountId={accountId}",
                ex);
        }
        catch (MatchRepositoryException ex)
        {
            var incidentGuid = Guid.NewGuid();
            string incidentId = incidentGuid.ToString(IncidentIdFormat);
            _logger.Error(
                $"The sanctioned player could not be taken out of the match; the sanction stays. " +
                $"AccountId={accountId}; IncidentId={incidentId}",
                ex);
        }
    }

    private static FaultException ReportServerFailure(Exception cause)
    {
        var incidentGuid = Guid.NewGuid();
        string incidentId = incidentGuid.ToString(IncidentIdFormat);
        _logger.Error($"The report could not be saved. IncidentId={incidentId}", cause);
        string reason = $"{ServerFailureReason} IncidentId={incidentId}";
        return new FaultException(reason);
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
