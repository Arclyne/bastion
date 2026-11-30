using System.Collections.Generic;
using Bastion.Domain.Statistics;

namespace Bastion.Server.Application.Ranking;

public interface IModeStatisticRepository
{
    void Add(ModeStatistic modeStatistic);

    IReadOnlyList<ModeStatistic> ListByAccount(int accountId);

    int CountQualified(RankingFilter filter);

    IReadOnlyList<ModeStatistic> ListQualifiedPage(RankingFilter filter, int skippedCount, int pageSize);

    int CountQualifiedAhead(RankingFilter filter, ModeStatistic statistic);
}
