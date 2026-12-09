using System;
using System.Linq;
using Bastion.Client.Networking.MatchHistory;
using Bastion.Contracts.Leaderboards;
using Bastion.Contracts.Matches;
using Bastion.Contracts.MatchHistory;
using Xunit;

namespace Bastion.Client.Tests.MatchHistory;

public sealed class TestMatchHistoryContractTranslator
{
    private const MatchHistoryRejectionReason UnknownReason = (MatchHistoryRejectionReason)99;
    private const int FirstPageIndex = 0;
    private const int OnePage = 1;
    private const short NoEloChange = 0;

    private static readonly DateTime _startedAt = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _endedAt = new(2026, 12, 9, 18, 4, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(MatchHistoryRejectionReason.InvalidSelection, MatchHistoryRejection.InvalidSelection)]
    [InlineData(MatchHistoryRejectionReason.GuestAccount, MatchHistoryRejection.GuestAccount)]
    public void ToRejection_KnownReason_MapsRejection(
        MatchHistoryRejectionReason reason,
        MatchHistoryRejection expected)
    {
        MatchHistoryRejection rejection = MatchHistoryContractTranslator.ToRejection(reason);

        Assert.Equal(expected, rejection);
    }

    [Fact]
    public void ToRejection_UnknownReason_ThrowsArgumentOutOfRangeException()
    {
        Action translate = () => MatchHistoryContractTranslator.ToRejection(UnknownReason);

        Assert.Throws<ArgumentOutOfRangeException>(translate);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ToHistoryPage_EntryEloFlag_KeepsWhetherTheEloChanged(bool hasEloChange)
    {
        MatchHistoryPage page = CreatePageWithOneEntry(hasEloChange);

        var historyPage = MatchHistoryContractTranslator.ToHistoryPage(page);

        HistoryMatch match = historyPage.Matches.Single();
        Assert.Equal(hasEloChange, match.Outcome.HasEloChange);
    }

    private static MatchHistoryPage CreatePageWithOneEntry(bool hasEloChange)
    {
        var entry = new MatchHistoryEntry
        {
            GameMode = LeaderboardGameMode.Classic,
            IsRanked = true,
            Result = ParticipationResult.Won,
            Placement = MatchHistoryEntry.NoPlacement,
            EndReason = MatchEndReason.Disconnection,
            EloChange = NoEloChange,
            HasEloChange = hasEloChange,
            StartedAt = _startedAt,
            EndedAt = _endedAt,
            Rivals = [],
        };
        return new MatchHistoryPage
        {
            Entries = [entry],
            PageIndex = FirstPageIndex,
            PageCount = OnePage,
        };
    }
}
