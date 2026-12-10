using System;
using System.Collections.Generic;
using Bastion.Contracts.Leaderboards;
using Bastion.Server.Application.Ranking;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Sessions;
using CoreWCF;
using log4net;

namespace Bastion.Server.Host.Leaderboards;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class LeaderboardService : ILeaderboardService
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(LeaderboardService));

    private readonly IRankingService _rankingService;
    private readonly TimeProvider _timeProvider;

    public LeaderboardService(IRankingService rankingService, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(rankingService);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _rankingService = rankingService;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public LeaderboardPage ListLeaderboardPage(string? sessionToken, LeaderboardSelection? selection)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        RankingSelection rankingSelection = RequireSelection(selection);
        Func<RankingPage> listLeaderboardPage =
            () => _rankingService.ListRankingPage(token, rankingSelection, GetUtcNow());
        RankingPage page = TranslateLeaderboardFailures(listLeaderboardPage);
        return LeaderboardTranslator.ToLeaderboardPage(page);
    }

    /// <inheritdoc/>
    public LeaderboardEntry[] SearchLeaderboardPlayers(string? sessionToken, LeaderboardSearchTerm? searchTerm)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        RankingSearchTerm rankingSearchTerm = RequireSearchTerm(searchTerm);
        Func<IReadOnlyList<RankingEntry>> searchLeaderboardPlayers =
            () => _rankingService.SearchRanking(token, rankingSearchTerm, GetUtcNow());
        IReadOnlyList<RankingEntry> entries = TranslateLeaderboardFailures(searchLeaderboardPlayers);
        return LeaderboardTranslator.ToLeaderboardEntries(entries);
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

    private static RankingSearchTerm RequireSearchTerm(LeaderboardSearchTerm? searchTerm)
    {
        if (searchTerm is null)
        {
            throw ReportMissingQuery(nameof(SearchLeaderboardPlayers));
        }

        return LeaderboardTranslator.ToRankingSearchTerm(searchTerm);
    }

    private static TResult TranslateLeaderboardFailures<TResult>(Func<TResult> operation)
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
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
