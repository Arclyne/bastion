using System;
using System.Collections.Generic;

namespace Bastion.Client.Networking.MatchHistory;

public sealed record HistoryPage
{
    public HistoryPage(IReadOnlyList<HistoryMatch> matches, int pageIndex, int pageCount)
    {
        ArgumentNullException.ThrowIfNull(matches);

        Matches = matches;
        PageIndex = pageIndex;
        PageCount = pageCount;
    }

    public IReadOnlyList<HistoryMatch> Matches { get; }

    public int PageIndex { get; }

    public int PageCount { get; }
}
