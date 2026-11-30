using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Ranking;
using Microsoft.EntityFrameworkCore;

namespace Bastion.Server.Adapters.Persistence.Repositories;

public sealed class ModeStatisticRepository : IModeStatisticRepository
{
    private readonly BastionDbContext _context;

    public ModeStatisticRepository(BastionDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public void Add(ModeStatistic modeStatistic)
    {
        ArgumentNullException.ThrowIfNull(modeStatistic);

        _context.ModeStatistics.Add(modeStatistic);
    }

    public IReadOnlyList<ModeStatistic> ListByAccount(int accountId)
    {
        IQueryable<ModeStatistic> accountStatistics = _context.ModeStatistics
            .AsNoTracking()
            .Where(statistic => statistic.AccountId == accountId)
            .OrderBy(statistic => statistic.GameModeId);
        return [.. accountStatistics];
    }

    public int CountQualified(RankingFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);

        IQueryable<ModeStatistic> qualifiedStatistics = SelectQualifiedStatistics(filter);
        return qualifiedStatistics.Count();
    }

    public IReadOnlyList<ModeStatistic> ListQualifiedPage(RankingFilter filter, int skippedCount, int pageSize)
    {
        ArgumentNullException.ThrowIfNull(filter);

        IQueryable<ModeStatistic> pageStatistics = SelectQualifiedStatistics(filter)
            .OrderByDescending(statistic => statistic.EloRating)
            .ThenBy(statistic => statistic.LastMatchAt)
            .ThenBy(statistic => statistic.AccountId)
            .Skip(skippedCount)
            .Take(pageSize);
        return [.. pageStatistics];
    }

    public int CountQualifiedAhead(RankingFilter filter, ModeStatistic statistic)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(statistic);

        IQueryable<ModeStatistic> qualifiedStatistics = SelectQualifiedStatistics(filter);
        short eloRating = statistic.EloRating;
        DateTime? lastMatchAt = statistic.LastMatchAt;
        int accountId = statistic.AccountId;
        IQueryable<ModeStatistic> higherRatedStatistics = qualifiedStatistics
            .Where(otherStatistic => otherStatistic.EloRating > eloRating);
        IQueryable<ModeStatistic> earlierAtSameRatingStatistics = qualifiedStatistics
            .Where(otherStatistic => otherStatistic.EloRating == eloRating)
            .Where(otherStatistic => otherStatistic.LastMatchAt < lastMatchAt);
        IQueryable<ModeStatistic> lowerIdAtSameMomentStatistics = qualifiedStatistics
            .Where(otherStatistic => otherStatistic.EloRating == eloRating)
            .Where(otherStatistic => otherStatistic.LastMatchAt == lastMatchAt)
            .Where(otherStatistic => otherStatistic.AccountId < accountId);
        IQueryable<ModeStatistic> statisticsAhead = higherRatedStatistics
            .Concat(earlierAtSameRatingStatistics)
            .Concat(lowerIdAtSameMomentStatistics);
        return statisticsAhead.Count();
    }

    private IQueryable<ModeStatistic> SelectQualifiedStatistics(RankingFilter filter)
    {
        IQueryable<int> activePlayerIds = _context.Accounts
            .FilterActivePlayers()
            .Select(account => account.AccountId);
        byte gameModeId = filter.GameModeId;
        IQueryable<ModeStatistic> qualifiedStatistics = _context.ModeStatistics
            .AsNoTracking()
            .Where(statistic => statistic.GameModeId == gameModeId)
            .Where(statistic => statistic.MatchesPlayed >= RankingPolicy.MinimumQualifyingMatches)
            .Where(statistic => activePlayerIds.Contains(statistic.AccountId));
        if (!filter.IsFriendsOnly)
        {
            return qualifiedStatistics;
        }

        IReadOnlyCollection<int> friendAndOwnAccountIds = filter.FriendAndOwnAccountIds;
        IQueryable<ModeStatistic> friendStatistics = qualifiedStatistics
            .Where(statistic => friendAndOwnAccountIds.Contains(statistic.AccountId));
        return friendStatistics;
    }
}
