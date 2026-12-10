using System;
using System.Collections.Generic;
using Bastion.Domain.GameModes;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Ranking;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeRankingService : IRankingService
{
    private const int NoAccountId = 0;
    private const int FirstPageIndex = 0;
    private const int OnePage = 1;
    private const int NoQualifiedPlayers = 0;
    private const short NoElo = 0;
    private const int NoMatches = 0;

    private static readonly RankingEntry _noEntry = new(
        new PlayerIdentity(NoAccountId, string.Empty, string.Empty),
        RankingEntry.NoPosition,
        new EloSummary(NoElo, NoMatches));

    public RankingPage PageAnswer { get; set; } = new(
        [],
        new RankingPaging(FirstPageIndex, OnePage, NoQualifiedPlayers),
        _noEntry);

    public IReadOnlyList<RankingEntry> EntriesAnswer { get; set; } = [];

    public Exception? Failure { get; set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public RankingSelection ReceivedSelection { get; private set; } = new(
        GameModeCode.Classic,
        RankingScope.Global,
        FirstPageIndex);

    public RankingSearchTerm ReceivedSearchTerm { get; private set; } = new(GameModeCode.Classic, string.Empty);

    public DateTime ReceivedNow { get; private set; }

    public RankingPage ListRankingPage(string sessionToken, RankingSelection selection, DateTime now)
    {
        ReceivedSelection = selection;
        RecordRequest(sessionToken, now);
        return PageAnswer;
    }

    public IReadOnlyList<RankingEntry> SearchRanking(string sessionToken, RankingSearchTerm searchTerm, DateTime now)
    {
        ReceivedSearchTerm = searchTerm;
        RecordRequest(sessionToken, now);
        return EntriesAnswer;
    }

    private void RecordRequest(string sessionToken, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }
}
