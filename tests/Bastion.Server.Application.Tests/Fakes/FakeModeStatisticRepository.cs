using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Ranking;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeModeStatisticRepository : IModeStatisticRepository
{
    private const byte NoGameModeId = 0;

    private readonly List<ModeStatistic> _qualifiedStatistics;

    public FakeModeStatisticRepository()
    {
        _qualifiedStatistics = [];
        ModeStatistics = [];
        LastCountedFilter = RankingFilter.CreateGlobal(NoGameModeId);
    }

    public List<ModeStatistic> ModeStatistics { get; }

    public RankingFilter LastCountedFilter { get; private set; }

    public void Add(ModeStatistic modeStatistic)
    {
        ModeStatistics.Add(modeStatistic);
    }

    public IReadOnlyList<ModeStatistic> ListByAccount(int accountId)
    {
        IEnumerable<ModeStatistic> accountStatistics = ModeStatistics
            .Where(statistic => statistic.AccountId == accountId)
            .OrderBy(statistic => statistic.GameModeId);
        return [.. accountStatistics];
    }

    public void AddQualifiedStatistic(ModeStatistic statistic)
    {
        _qualifiedStatistics.Add(statistic);
    }

    public int CountQualified(RankingFilter filter)
    {
        LastCountedFilter = filter;
        List<ModeStatistic> qualifiedStatistics = SelectQualifiedStatistics(filter);
        return qualifiedStatistics.Count;
    }

    public IReadOnlyList<ModeStatistic> ListQualifiedPage(RankingFilter filter, int skippedCount, int pageSize)
    {
        IEnumerable<ModeStatistic> pageStatistics = SelectQualifiedStatistics(filter)
            .Skip(skippedCount)
            .Take(pageSize);
        return [.. pageStatistics];
    }

    public int CountQualifiedAhead(RankingFilter filter, ModeStatistic statistic)
    {
        List<ModeStatistic> qualifiedStatistics = SelectQualifiedStatistics(filter);
        return qualifiedStatistics.FindIndex(candidate => candidate.AccountId == statistic.AccountId);
    }

    private List<ModeStatistic> SelectQualifiedStatistics(RankingFilter filter)
    {
        if (!filter.IsFriendsOnly)
        {
            return _qualifiedStatistics;
        }

        IEnumerable<ModeStatistic> friendStatistics = _qualifiedStatistics
            .Where(statistic => filter.FriendAndOwnAccountIds.Contains(statistic.AccountId));
        return [.. friendStatistics];
    }
}
