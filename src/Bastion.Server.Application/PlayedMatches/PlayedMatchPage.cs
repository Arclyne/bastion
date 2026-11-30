using System;
using System.Collections.Generic;

namespace Bastion.Server.Application.PlayedMatches;

public sealed record PlayedMatchPage
{
    public PlayedMatchPage(IReadOnlyList<PlayedMatchEntry> entries, int pageIndex, int pageCount)
    {
        ArgumentNullException.ThrowIfNull(entries);

        Entries = entries;
        PageIndex = pageIndex;
        PageCount = pageCount;
    }

    public IReadOnlyList<PlayedMatchEntry> Entries { get; }

    public int PageIndex { get; }

    public int PageCount { get; }
}
