using System;

namespace Bastion.Server.Application.Ranking;

public sealed record RankingPaging(int PageIndex, int PageCount, int QualifiedPlayerCount)
{
    private const int FirstPageIndex = 0;
    private const int MinimumPageCount = 1;

    public static RankingPaging Create(int qualifiedPlayerCount, int requestedPageIndex, int pageSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(qualifiedPlayerCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);

        int neededPageCount = CountNeededPages(qualifiedPlayerCount, pageSize);
        int pageCount = Math.Max(neededPageCount, MinimumPageCount);
        int lastPageIndex = pageCount - 1;
        int pageIndex = Math.Clamp(requestedPageIndex, FirstPageIndex, lastPageIndex);
        return new RankingPaging(pageIndex, pageCount, qualifiedPlayerCount);
    }

    private static int CountNeededPages(int qualifiedPlayerCount, int pageSize)
    {
        int rowsRoundedUpToFullPage = qualifiedPlayerCount + pageSize - 1;
        int neededPageCount = rowsRoundedUpToFullPage / pageSize;
        return neededPageCount;
    }
}
