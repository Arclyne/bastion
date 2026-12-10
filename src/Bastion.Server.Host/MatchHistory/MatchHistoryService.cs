using System;
using System.Data.Common;
using Bastion.Contracts.MatchHistory;
using Bastion.Server.Application.PlayedMatches;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Sessions;
using CoreWCF;
using log4net;

namespace Bastion.Server.Host.MatchHistory;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class MatchHistoryService : IMatchHistoryService
{
    private const string ServerFailureReason = "The server could not read the match history.";
    private const string IncidentIdFormat = "N";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchHistoryService));

    private readonly IPlayedMatchService _playedMatchService;
    private readonly TimeProvider _timeProvider;

    public MatchHistoryService(IPlayedMatchService playedMatchService, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(playedMatchService);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _playedMatchService = playedMatchService;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public MatchHistoryPage ListMatchHistory(string? sessionToken, MatchHistorySelection? selection)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        PlayedMatchSelection playedMatchSelection = MatchHistoryTranslator.RequireSelection(selection);
        Func<MatchHistoryPage> listMatchHistory = () => ListMatchHistoryThroughApplication(token, playedMatchSelection);
        return TranslateHistoryFailures(nameof(ListMatchHistory), listMatchHistory);
    }

    private MatchHistoryPage ListMatchHistoryThroughApplication(string token, PlayedMatchSelection selection)
    {
        PlayedMatchPage page = _playedMatchService.ListPlayedMatches(token, selection, GetUtcNow());
        return MatchHistoryTranslator.ToMatchHistoryPage(page);
    }

    private static TResult TranslateHistoryFailures<TResult>(string operationName, Func<TResult> operation)
    {
        try
        {
            return operation();
        }
        catch (InvalidSessionException ex)
        {
            throw SessionTranslator.ToFault(ex);
        }
        catch (GuestAccountException ex)
        {
            throw MatchHistoryTranslator.ToFault(ex);
        }
        catch (DbException ex)
        {
            throw ReportServerFailure(operationName, ex);
        }
    }

    private static FaultException ReportServerFailure(string operationName, Exception cause)
    {
        var incidentGuid = Guid.NewGuid();
        string incidentId = incidentGuid.ToString(IncidentIdFormat);
        _logger.Error(
            $"The match history could not be read. Operation={operationName}; IncidentId={incidentId}",
            cause);
        string reason = $"{ServerFailureReason} IncidentId={incidentId}";
        return new FaultException(reason);
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
