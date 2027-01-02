using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Screens.Matches.Closure;
using Xunit;

namespace Bastion.Client.Tests.Screens.Matches;

public sealed class TestMatchEndText
{
    private const int SeveralMoves = 12;
    private const int PlayedSeconds = 95;
    private const byte RemainingWalls = 7;
    private const EndedMatchReason UnknownEndReason = (EndedMatchReason)99;
    private const int NoMoves = 0;
    private const int OneMove = 1;
    private const byte ThirdTurnOrder = 3;
    private const byte ThirdPlacement = 3;
    private const byte NoWalls = 0;

    [Fact]
    public void FormatSummary_OneMove_UsesTheSingular()
    {
        string summaryText = MatchEndText.FormatSummary(OneMove, PlayedSeconds, RemainingWalls);

        Assert.StartsWith(Strings.MatchEndOneMove, summaryText, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatSummary_SeveralMoves_UsesThePlural()
    {
        string expectedStart = string.Format(CultureInfo.CurrentCulture, Strings.MatchEndMovesFormat, SeveralMoves);

        string summaryText = MatchEndText.FormatSummary(SeveralMoves, PlayedSeconds, RemainingWalls);

        Assert.StartsWith(expectedStart, summaryText, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(EndedMatchReason.Goal, nameof(Strings.MatchEndOwnGoal))]
    [InlineData(EndedMatchReason.Timeout, nameof(Strings.MatchEndOwnTimeout))]
    [InlineData(EndedMatchReason.Resignation, nameof(Strings.MatchEndOwnResignation))]
    [InlineData(EndedMatchReason.Draw, nameof(Strings.MatchEndAgreedDraw))]
    [InlineData(EndedMatchReason.Abandonment, nameof(Strings.MatchEndOwnAbandonment))]
    [InlineData(EndedMatchReason.Disconnection, nameof(Strings.MatchEndOwnLostConnection))]
    public void DescribeOwnReason_KnownEndReason_ReturnsItsText(EndedMatchReason endReason, string expectedKey)
    {
        string? expectedText = Strings.ResourceManager.GetString(expectedKey, Strings.Culture);

        string reasonText = MatchEndText.DescribeOwnReason(endReason);

        Assert.Equal(expectedText, reasonText);
    }

    [Fact]
    public void DescribeOwnReason_UnknownEndReason_ThrowsArgumentOutOfRangeException()
    {
        Action describe = () => MatchEndText.DescribeOwnReason(UnknownEndReason);

        Assert.Throws<ArgumentOutOfRangeException>(describe);
    }

    [Theory]
    [InlineData(EndedMatchReason.Goal, nameof(Strings.MatchEndRivalGoalFormat))]
    [InlineData(EndedMatchReason.Timeout, nameof(Strings.MatchEndRivalTimeoutFormat))]
    [InlineData(EndedMatchReason.Resignation, nameof(Strings.MatchEndRivalResignationFormat))]
    [InlineData(EndedMatchReason.Draw, nameof(Strings.MatchEndAgreedDraw))]
    [InlineData(EndedMatchReason.Abandonment, nameof(Strings.MatchEndRivalAbandonmentFormat))]
    [InlineData(EndedMatchReason.Disconnection, nameof(Strings.MatchEndRivalLostConnectionFormat))]
    public void DescribeRivalReason_KnownEndReason_NamesTheRival(EndedMatchReason endReason, string expectedFormatKey)
    {
        string expectedFormat = Strings.ResourceManager.GetString(expectedFormatKey, Strings.Culture) ?? string.Empty;
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            expectedFormat,
            JoinedMatchSampleFactory.RivalNickname);

        string reasonText = MatchEndText.DescribeRivalReason(endReason, JoinedMatchSampleFactory.RivalNickname);

        Assert.Equal(expectedText, reasonText);
    }

    [Fact]
    public void DescribeRivalReason_UnknownEndReason_ThrowsArgumentOutOfRangeException()
    {
        Action describe = () => MatchEndText.DescribeRivalReason(UnknownEndReason, JoinedMatchSampleFactory.RivalNickname);

        Assert.Throws<ArgumentOutOfRangeException>(describe);
    }

    [Theory]
    [InlineData(StandingResult.Won, OneMove, nameof(Strings.MatchEndShortestPathVerdict))]
    [InlineData(StandingResult.Lost, OneMove, nameof(Strings.MatchEndShortestPathVerdict))]
    [InlineData(StandingResult.Draw, NoMoves, nameof(Strings.MatchEndNoMovesVerdict))]
    [InlineData(StandingResult.Draw, OneMove, nameof(Strings.MatchEndEqualPathsVerdict))]
    public void DescribeDisconnectionVerdict_OwnResultAndMoves_ReturnsTheVerdict(
        StandingResult ownResult,
        int moveCount,
        string expectedKey)
    {
        string? expectedText = Strings.ResourceManager.GetString(expectedKey, Strings.Culture);

        string verdictText = MatchEndText.DescribeDisconnectionVerdict(ownResult, moveCount);

        Assert.Equal(expectedText, verdictText);
    }

    [Fact]
    public void DescribeResult_LostOnTime_SaysRanOutOfTime()
    {
        var standing = new PlayerStanding
        {
            TurnOrder = ThirdTurnOrder,
            Result = StandingResult.Lost,
            Placement = ThirdPlacement,
            EndReason = EndedMatchReason.Timeout,
            InitialElo = null,
            FinalElo = null,
            RemainingWalls = NoWalls,
        };

        string resultText = MatchEndText.DescribeResult(standing, hasAbandoned: false);

        Assert.Equal(Strings.MatchEndResultRanOutOfTime, resultText);
    }
}
