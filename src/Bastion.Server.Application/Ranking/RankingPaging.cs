using System;

namespace Bastion.Server.Application.Ranking;

public sealed record RankingPaging(int PageIndex, int PageCount, int QualifiedCount)
{
    private const int FirstPageIndex = 0;
    private const int MinimumPageCount = 1;

    public static RankingPaging Create(int qualifiedCount, int requestedPageIndex, int pageSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(qualifiedCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);

        int neededPageCount = CountNeededPages(qualifiedCount, pageSize);
        int pageCount = Math.Max(neededPageCount, MinimumPageCount);
        int lastPageIndex = pageCount - 1;
        int pageIndex = Math.Clamp(requestedPageIndex, FirstPageIndex, lastPageIndex);
        return new RankingPaging(pageIndex, pageCount, qualifiedCount);
    }

    private static int CountNeededPages(int qualifiedCount, int pageSize)
    {
        int rowsRoundedUpToFullPage = qualifiedCount + pageSize - 1;
        int neededPageCount = rowsRoundedUpToFullPage / pageSize;
        return neededPageCount;
    }
}
