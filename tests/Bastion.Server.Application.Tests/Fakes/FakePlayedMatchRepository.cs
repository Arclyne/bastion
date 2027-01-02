using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Server.Application.PlayedMatches;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakePlayedMatchRepository : IPlayedMatchRepository
{
    private const int NoAccountId = 0;

    public FakePlayedMatchRepository()
    {
        PlayedMatches = [];
        SharedMatches = [];
        LastFilter = new PlayedMatchFilter(NoAccountId, [], []);
    }

    public List<PlayedMatch> PlayedMatches { get; }

    public List<SharedMatch> SharedMatches { get; }

    public int FinishedCount { get; set; }

    public PlayedMatchFilter LastFilter { get; private set; }

    public int LastSkippedCount { get; private set; }

    public int LastFirstAccountId { get; private set; }

    public int CountFinished(PlayedMatchFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);

        LastFilter = filter;
        return FinishedCount;
    }

    public IReadOnlyList<PlayedMatch> ListFinishedPage(PlayedMatchFilter filter, int skippedCount, int pageSize)
    {
        ArgumentNullException.ThrowIfNull(filter);

        LastFilter = filter;
        LastSkippedCount = skippedCount;
        IEnumerable<PlayedMatch> pageMatches = PlayedMatches
            .Take(pageSize);
        return [.. pageMatches];
    }

    public IReadOnlyList<SharedMatch> ListSharedFinished(int firstAccountId, int secondAccountId)
    {
        LastFirstAccountId = firstAccountId;
        return [.. SharedMatches];
    }
}
