using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Ranking;
using Bastion.Domain.Profiles;
using Bastion.Domain.Statistics;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeLeaderboardClient : ILeaderboardClient
{
    private const int FirstPageIndex = 0;
    private const int OnePage = 1;
    private const int NoMatches = 0;

    public FakeLeaderboardClient()
    {
        Selections = [];
        SearchTerms = [];
        FoundEntries = [];
        var player = new PlayerTag(string.Empty, string.Empty);
        var avatar = new PlayerAvatar(ProfilePolicy.FirstIconId, string.Empty);
        var eloSummary = new EloSummary(ModeStatistic.DefaultEloRating, NoMatches);
        var ownEntry = new RankingEntry(player, avatar, RankingEntry.NoPosition, eloSummary);
        var paging = new RankingPaging(FirstPageIndex, OnePage);
        RankingEntry[] noEntries = [];
        ReturnedPage = new RankingPage(noEntries, paging, ownEntry);
    }

    public List<RankingSelection> Selections { get; }

    public List<RankingSearchTerm> SearchTerms { get; }

    public RankingPage ReturnedPage { get; set; }

    public IReadOnlyList<RankingEntry> FoundEntries { get; set; }

    public Exception? PageFailure { get; set; }

    public Exception? SearchFailure { get; set; }

    public Func<Task>? DuringPageRequest { get; set; }

    public RankingPage ListLeaderboardPage(string sessionToken, RankingSelection selection)
    {
        Selections.Add(selection);
        RunDuringPageRequest();
        ThrowFailure(PageFailure);
        return ReturnedPage;
    }

    public IReadOnlyList<RankingEntry> SearchLeaderboardPlayers(string sessionToken, RankingSearchTerm searchTerm)
    {
        SearchTerms.Add(searchTerm);
        ThrowFailure(SearchFailure);
        return FoundEntries;
    }

    private void RunDuringPageRequest()
    {
        if (DuringPageRequest is null)
        {
            return;
        }

        Func<Task> duringPageRequest = DuringPageRequest;
        DuringPageRequest = null;
        Task interruption = duringPageRequest();
        interruption.Wait();
    }

    private static void ThrowFailure(Exception? failure)
    {
        if (failure is not null)
        {
            throw failure;
        }
    }
}
