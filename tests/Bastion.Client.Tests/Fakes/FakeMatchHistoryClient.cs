using System;
using Bastion.Client.Networking.MatchHistory;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeMatchHistoryClient : IMatchHistoryClient
{
    private const int FirstPageIndex = 0;
    private const int OnePage = 1;

    public FakeMatchHistoryClient()
    {
        ShownPage = new HistoryPage([], FirstPageIndex, OnePage);
        LastQuery = new MatchHistoryQuery(HistoryModeFilter.Any, HistoryEndFilter.Any, FirstPageIndex);
    }

    public HistoryPage ShownPage { get; set; }

    public Exception? LoadFailure { get; set; }

    public MatchHistoryQuery LastQuery { get; private set; }

    public HistoryPage ListMatchHistory(string sessionToken, MatchHistoryQuery query)
    {
        LastQuery = query;
        if (LoadFailure is not null)
        {
            throw LoadFailure;
        }

        return ShownPage;
    }
}
