using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.MatchHistory;
using Bastion.Client.Networking.Ranking;

namespace Bastion.Client.Screens.MainMenu.History;

public static class HistoryText
{
    private const string ShortDurationFormat = @"m\:ss";
    private const string LongDurationFormat = @"h\:mm\:ss";
    private const string EndDateFormat = "d MMM yyyy";
    private const string GainSign = "+";
    private const short NoChange = 0;

    private static readonly TimeSpan _oneHour = TimeSpan.FromHours(1);

    public static string DescribeResult(HistoryOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);

        bool isOnTime = outcome.EndReason == EndedMatchReason.Timeout;
        switch (outcome.Result)
        {
            case StandingResult.Won:
                return isOnTime ? Strings.MatchHistoryWonOnTime : Strings.MatchHistoryWon;
            case StandingResult.Lost:
                return isOnTime ? Strings.MatchHistoryLostOnTime : Strings.MatchHistoryLost;
            case StandingResult.Draw:
                return Strings.MatchHistoryDraw;
            default:
                throw new ArgumentOutOfRangeException(nameof(outcome), outcome.Result, "Unsupported match result.");
        }
    }

    public static string DescribeRivals(IReadOnlyList<PlayerTag> rivals)
    {
        ArgumentNullException.ThrowIfNull(rivals);

        IEnumerable<string> rivalNames = rivals
            .Select(rival => PlayerNameText.Show(rival.Nickname));
        string joinedNames = string.Join(Strings.MatchHistoryRivalSeparator, rivalNames);
        return string.Format(CultureInfo.CurrentCulture, Strings.MatchHistoryRivalsFormat, joinedNames);
    }

    public static string DescribeDetail(HistoryMatch match)
    {
        ArgumentNullException.ThrowIfNull(match);

        string modeName = DescribeMode(match.Lineup.GameMode);
        string endName = DescribeEnd(match.Outcome.EndReason);
        string duration = DescribeDuration(match.Period.Duration);
        DateTime localEndedAt = match.Period.EndedAt.ToLocalTime();
        string endDate = localEndedAt.ToString(EndDateFormat, CultureInfo.CurrentCulture);
        return string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchHistoryDetailFormat,
            modeName,
            endName,
            duration,
            endDate);
    }

    public static string DescribeElo(HistoryMatch match)
    {
        ArgumentNullException.ThrowIfNull(match);

        if (!match.Lineup.IsRanked)
        {
            return Strings.MatchHistoryUnranked;
        }

        short eloChange = match.Outcome.EloChange;
        string changeText = eloChange.ToString(CultureInfo.CurrentCulture);
        string signedChange = eloChange > NoChange ? GainSign + changeText : changeText;
        return string.Format(CultureInfo.CurrentCulture, Strings.MatchHistoryEloFormat, signedChange);
    }

    private static string DescribeMode(RankingGameMode gameMode)
    {
        switch (gameMode)
        {
            case RankingGameMode.Classic:
                return Strings.PlayerCardModeClassic;
            case RankingGameMode.FourPlayers:
                return Strings.PlayerCardModeFourPlayers;
            case RankingGameMode.Quick:
                return Strings.PlayerCardModeQuick;
            default:
                throw new ArgumentOutOfRangeException(nameof(gameMode), gameMode, "Unsupported game mode.");
        }
    }

    private static string DescribeEnd(EndedMatchReason endReason)
    {
        switch (endReason)
        {
            case EndedMatchReason.Goal:
                return Strings.MatchHistoryEndGoal;
            case EndedMatchReason.Timeout:
                return Strings.MatchHistoryEndTimeout;
            case EndedMatchReason.Draw:
                return Strings.MatchHistoryEndDraw;
            case EndedMatchReason.Resignation:
            case EndedMatchReason.Abandonment:
                return Strings.MatchHistoryEndAbandonment;
            default:
                throw new ArgumentOutOfRangeException(nameof(endReason), endReason, "Unsupported end reason.");
        }
    }

    private static string DescribeDuration(TimeSpan duration)
    {
        string durationFormat = duration >= _oneHour ? LongDurationFormat : ShortDurationFormat;
        return duration.ToString(durationFormat, CultureInfo.CurrentCulture);
    }
}
