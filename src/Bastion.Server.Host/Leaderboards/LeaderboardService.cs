using System;
using System.Collections.Generic;
using System.Data.Common;
using Bastion.Contracts.Leaderboards;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Ranking;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Sessions;
using CoreWCF;
using log4net;
using Microsoft.Extensions.DependencyInjection;

namespace Bastion.Server.Host.Leaderboards;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class LeaderboardService : ILeaderboardService
{
    private const string ServerFailureReason = "The server could not read the leaderboard.";
    private const string IncidentIdFormat = "N";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(LeaderboardService));

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;

    public LeaderboardService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public LeaderboardPage ListLeaderboardPage(string? sessionToken, LeaderboardSelection? selection)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        RankingSelection rankingSelection = RequireSelection(selection);
        Func<LeaderboardPage> listLeaderboardPage = () => ListLeaderboardPageInRequestScope(token, rankingSelection);
        return TranslateLeaderboardFailures(nameof(ListLeaderboardPage), listLeaderboardPage);
    }

    /// <inheritdoc/>
    public LeaderboardEntry[] SearchLeaderboardPlayers(string? sessionToken, LeaderboardSearchTerm? searchTerm)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        RankingSearchTerm rankingSearchTerm = RequireSearchTerm(searchTerm);
        Func<LeaderboardEntry[]> searchLeaderboardPlayers = () => SearchLeaderboardPlayersInRequestScope(
            token,
            rankingSearchTerm);
        return TranslateLeaderboardFailures(nameof(SearchLeaderboardPlayers), searchLeaderboardPlayers);
    }

    private static RankingSelection RequireSelection(LeaderboardSelection? selection)
    {
        if (selection is null)
        {
            throw ReportMissingQuery(nameof(ListLeaderboardPage));
        }

        return LeaderboardTranslator.ToRankingSelection(selection);
    }

    private static FaultException<LeaderboardRejectedFault> ReportMissingQuery(string operationName)
    {
        _logger.Warn($"A leaderboard request arrived without its query. Operation={operationName}");
        var missingQuery = new RankingRejectedException(RankingRejection.MissingQuery);
        return LeaderboardTranslator.ToFault(missingQuery);
    }

    private LeaderboardPage ListLeaderboardPageInRequestScope(string token, RankingSelection selection)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IRankingService rankingService = scope.ServiceProvider.GetRequiredService<IRankingService>();
        RankingPage page = rankingService.ListRankingPage(token, selection, GetUtcNow());
        return LeaderboardTranslator.ToLeaderboardPage(page);
    }

    private static RankingSearchTerm RequireSearchTerm(LeaderboardSearchTerm? searchTerm)
    {
        if (searchTerm is null)
        {
            throw ReportMissingQuery(nameof(SearchLeaderboardPlayers));
        }

        return LeaderboardTranslator.ToRankingSearchTerm(searchTerm);
    }

    private LeaderboardEntry[] SearchLeaderboardPlayersInRequestScope(string token, RankingSearchTerm searchTerm)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IRankingService rankingService = scope.ServiceProvider.GetRequiredService<IRankingService>();
        IReadOnlyList<RankingEntry> entries = rankingService.SearchRanking(token, searchTerm, GetUtcNow());
        return LeaderboardTranslator.ToLeaderboardEntries(entries);
    }

    private static TResult TranslateLeaderboardFailures<TResult>(string operationName, Func<TResult> operation)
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
            throw LeaderboardTranslator.ToFault(ex);
        }
        catch (RankingRejectedException ex)
        {
            throw LeaderboardTranslator.ToFault(ex);
        }
        catch (MatchRepositoryException ex)
        {
            throw ReportServerFailure(operationName, ex);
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
        _logger.Error($"The leaderboard could not be read. Operation={operationName}; IncidentId={incidentId}", cause);
        string reason = $"{ServerFailureReason} IncidentId={incidentId}";
        return new FaultException(reason);
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
