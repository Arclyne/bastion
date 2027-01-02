using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Matches.Closure;

namespace Bastion.Client.Screens.Matches.Closure;

public static class MatchEndText
{
    private const string EloTransitionFormat = "{0} » {1}";
    private const string EloChangeFormat = "+0;-0;0";
    private const string PlayedTimeFormat = "{0}:{1:00}";
    private const int SecondsPerMinute = 60;
    private const int OneWall = 1;
    private const int OneMove = 1;
    private const int FourPlayerCount = 4;
    private const int NoMoves = 0;
    private const string NoPlacement = "-";
    private const string UnsupportedEndReasonMessage = "Unsupported match end reason.";

    public static string DescribeTitle(PlayerStanding ownStanding, int playerCount)
    {
        ArgumentNullException.ThrowIfNull(ownStanding);

        if (playerCount == FourPlayerCount)
        {
            return DescribePlacement(ownStanding);
        }

        return ownStanding.Result switch
        {
            StandingResult.Won => Strings.MatchEndVictoryTitle,
            StandingResult.Lost => Strings.MatchEndDefeatTitle,
            StandingResult.Draw => Strings.MatchEndDrawTitle,
            StandingResult.StillPlaying => Strings.MatchOverTitle,
            _ => throw new ArgumentOutOfRangeException(nameof(ownStanding), ownStanding.Result, "Unsupported standing result."),
        };
    }

    public static string DescribeOwnReason(EndedMatchReason endReason)
    {
        return endReason switch
        {
            EndedMatchReason.Goal => Strings.MatchEndOwnGoal,
            EndedMatchReason.Timeout => Strings.MatchEndOwnTimeout,
            EndedMatchReason.Resignation => Strings.MatchEndOwnResignation,
            EndedMatchReason.Draw => Strings.MatchEndAgreedDraw,
            EndedMatchReason.Abandonment => Strings.MatchEndOwnAbandonment,
            EndedMatchReason.Disconnection => Strings.MatchEndOwnLostConnection,
            _ => throw new ArgumentOutOfRangeException(nameof(endReason), endReason, UnsupportedEndReasonMessage),
        };
    }

    public static string DescribeRivalReason(EndedMatchReason endReason, string rivalNickname)
    {
        ArgumentNullException.ThrowIfNull(rivalNickname);

        string reasonFormat = FindRivalReasonFormat(endReason);
        string rivalName = PlayerNameText.Show(rivalNickname);
        return string.Format(CultureInfo.CurrentCulture, reasonFormat, rivalName);
    }

    public static string DescribeDisconnectionVerdict(StandingResult ownResult, int moveCount)
    {
        if (ownResult != StandingResult.Draw)
        {
            return Strings.MatchEndShortestPathVerdict;
        }

        if (moveCount == NoMoves)
        {
            return Strings.MatchEndNoMovesVerdict;
        }

        return Strings.MatchEndEqualPathsVerdict;
    }

    public static string DescribeMatchGoesOn(int activePlayerCount)
    {
        return string.Format(CultureInfo.CurrentCulture, Strings.MatchEndGoesOnFormat, activePlayerCount);
    }

    public static string DescribeResult(PlayerStanding standing, bool hasAbandoned)
    {
        ArgumentNullException.ThrowIfNull(standing);

        if (standing.Result == StandingResult.StillPlaying)
        {
            return Strings.MatchEndResultPlaying;
        }

        bool hasLeft = hasAbandoned || standing.EndReason == EndedMatchReason.Abandonment;
        if (hasLeft)
        {
            return Strings.MatchEndResultLeft;
        }

        return standing.EndReason switch
        {
            EndedMatchReason.Goal => Strings.MatchEndResultGoal,
            EndedMatchReason.Timeout => Strings.MatchEndResultRanOutOfTime,
            null or EndedMatchReason.Resignation or EndedMatchReason.Draw or EndedMatchReason.Abandonment
                or EndedMatchReason.Disconnection => DescribeFinalResult(standing.Result),
            _ => throw new ArgumentOutOfRangeException(nameof(standing), standing.EndReason, null),
        };
    }

    public static string FormatPlace(PlayerStanding standing, int playerCount)
    {
        ArgumentNullException.ThrowIfNull(standing);

        if (playerCount != FourPlayerCount)
        {
            return string.Empty;
        }

        if (standing.Placement is not null)
        {
            return standing.Placement.Value.ToString(CultureInfo.CurrentCulture);
        }

        return NoPlacement;
    }

    public static string FormatEloTransition(short initialElo, short finalElo)
    {
        return string.Format(CultureInfo.CurrentCulture, EloTransitionFormat, initialElo, finalElo);
    }

    public static string FormatEloChange(int eloChange)
    {
        return eloChange.ToString(EloChangeFormat, CultureInfo.CurrentCulture);
    }

    public static string FormatSummary(int moveCount, int playedSeconds, byte remainingWalls)
    {
        int minutes = playedSeconds / SecondsPerMinute;
        int seconds = playedSeconds % SecondsPerMinute;
        string playedTime = string.Format(CultureInfo.InvariantCulture, PlayedTimeFormat, minutes, seconds);
        string summaryFormat = remainingWalls == OneWall
            ? Strings.MatchEndSummaryOneWallFormat
            : Strings.MatchEndSummaryFormat;
        string movesText = DescribeMoveCount(moveCount);
        return string.Format(CultureInfo.CurrentCulture, summaryFormat, movesText, playedTime, remainingWalls);
    }

    private static string DescribeMoveCount(int moveCount)
    {
        if (moveCount == OneMove)
        {
            return Strings.MatchEndOneMove;
        }

        return string.Format(CultureInfo.CurrentCulture, Strings.MatchEndMovesFormat, moveCount);
    }

    private static string DescribePlacement(PlayerStanding ownStanding)
    {
        if (ownStanding.Placement is null)
        {
            return Strings.MatchOverTitle;
        }

        return PlacementText.Show(ownStanding.Placement.Value);
    }

    private static string FindRivalReasonFormat(EndedMatchReason endReason)
    {
        return endReason switch
        {
            EndedMatchReason.Goal => Strings.MatchEndRivalGoalFormat,
            EndedMatchReason.Timeout => Strings.MatchEndRivalTimeoutFormat,
            EndedMatchReason.Resignation => Strings.MatchEndRivalResignationFormat,
            EndedMatchReason.Draw => Strings.MatchEndAgreedDraw,
            EndedMatchReason.Abandonment => Strings.MatchEndRivalAbandonmentFormat,
            EndedMatchReason.Disconnection => Strings.MatchEndRivalLostConnectionFormat,
            _ => throw new ArgumentOutOfRangeException(nameof(endReason), endReason, UnsupportedEndReasonMessage),
        };
    }

    private static string DescribeFinalResult(StandingResult result)
    {
        return result switch
        {
            StandingResult.Won => Strings.MatchEndResultWon,
            StandingResult.Lost => Strings.MatchEndResultLost,
            StandingResult.Draw => Strings.MatchEndResultDraw,
            StandingResult.StillPlaying => throw new ArgumentOutOfRangeException(nameof(result), result, "A match still in play has no final result."),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, "Unsupported final result."),
        };
    }
}
