using System;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.MatchHistory;
using Bastion.Client.Networking.Ranking;

namespace Bastion.Client.Tests.Screens.MainMenu.History;

public static class HistoryMatchSampleFactory
{
    public const string RivalNickname = "mar_rt";
    public const short GainedElo = 16;

    private const string RivalFriendCode = "MRT4KQ";
    private const short NoEloChange = 0;

    private static readonly DateTime _startedAt = new DateTime(2026, 11, 28, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _endedAt = new DateTime(2026, 11, 28, 18, 12, 34, DateTimeKind.Utc);

    public static HistoryMatch CreateRanked(StandingResult result, EndedMatchReason endReason, short eloChange)
    {
        var outcome = new HistoryOutcome(result, endReason, eloChange);
        return Create(isRanked: true, outcome);
    }

    public static HistoryMatch CreatePrivate(StandingResult result, EndedMatchReason endReason)
    {
        var outcome = new HistoryOutcome(result, endReason, NoEloChange);
        return Create(isRanked: false, outcome);
    }

    private static HistoryMatch Create(bool isRanked, HistoryOutcome outcome)
    {
        var rival = new PlayerTag(RivalNickname, RivalFriendCode);
        var lineup = new HistoryLineup(RankingGameMode.Classic, isRanked, [rival]);
        var period = new MatchPeriod(_startedAt, _endedAt);
        return new HistoryMatch(lineup, outcome, period);
    }
}
