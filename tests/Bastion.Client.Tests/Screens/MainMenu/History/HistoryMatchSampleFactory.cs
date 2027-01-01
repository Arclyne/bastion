using System;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.MatchHistory;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Networking.Ranking;

namespace Bastion.Client.Tests.Screens.MainMenu.History;

public static class HistoryMatchSampleFactory
{
    public const string RivalNickname = "mar_rt";
    public const short GainedElo = 16;

    private const string RivalFriendCode = "MRT4KQ";
    private const short NoEloChange = 0;

    private static readonly DateTime _startedAt = new(2026, 11, 28, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _endedAt = new(2026, 11, 28, 18, 12, 34, DateTimeKind.Utc);

    public static HistoryMatch CreateRanked(HistoryResult result, EndedMatchReason endReason, short eloChange)
    {
        var outcome = new HistoryOutcome
        {
            Result = result,
            EndReason = endReason,
            HasEloChange = true,
            EloChange = eloChange,
        };
        return Create(outcome);
    }

    public static HistoryMatch CreateWithoutElo(HistoryResult result, EndedMatchReason endReason)
    {
        var outcome = new HistoryOutcome
        {
            Result = result,
            EndReason = endReason,
            HasEloChange = false,
            EloChange = NoEloChange,
        };
        return Create(outcome);
    }

    public static HistoryMatch CreateAgainst(string rivalNickname)
    {
        var outcome = new HistoryOutcome
        {
            Result = HistoryResult.Won,
            EndReason = EndedMatchReason.Goal,
            HasEloChange = false,
            EloChange = NoEloChange,
        };
        return Create(rivalNickname, outcome);
    }

    private static HistoryMatch Create(HistoryOutcome outcome)
    {
        return Create(RivalNickname, outcome);
    }

    private static HistoryMatch Create(string rivalNickname, HistoryOutcome outcome)
    {
        var rival = new PlayerTag(rivalNickname, RivalFriendCode);
        var lineup = new HistoryLineup(RankingGameMode.Classic, [rival]);
        var period = new MatchPeriod(_startedAt, _endedAt);
        return new HistoryMatch(lineup, outcome, period);
    }
}
