using System;
using System.Collections.Generic;

namespace Bastion.Client.Networking.Ranking;

public sealed record RankingPage
{
    public RankingPage(IReadOnlyList<RankingEntry> entries, RankingPaging paging, RankingEntry ownEntry)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(paging);
        ArgumentNullException.ThrowIfNull(ownEntry);

        Entries = entries;
        Paging = paging;
        OwnEntry = ownEntry;
    }

    public IReadOnlyList<RankingEntry> Entries { get; }

    public RankingPaging Paging { get; }

    public RankingEntry OwnEntry { get; }
}
