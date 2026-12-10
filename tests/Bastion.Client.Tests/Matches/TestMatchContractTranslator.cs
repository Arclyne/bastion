using System;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Contracts.Matches;
using Bastion.Contracts.Notifications.Matches;
using Xunit;
using DepartureSummary = (
    int MatchId,
    Bastion.Client.Networking.Matches.Closure.EndedMatchReason EndReason,
    byte DepartingTurnOrder,
    int ActivePlayerCount,
    bool IsRanked);
using EndingSummary = (
    int MatchId,
    Bastion.Client.Networking.Matches.Closure.EndedMatchReason EndReason,
    byte DecidingTurnOrder,
    bool IsRanked,
    int MoveCount,
    int PlayedSeconds);
using ProgressSummary = (byte NextTurnOrder, short NextMoveNumber, int MoveCount, int PlayedSeconds);

namespace Bastion.Client.Tests.Matches;

public sealed class TestMatchContractTranslator
{
    private const int MatchId = 42;
    private const byte FirstTurn = 1;
    private const byte SecondTurn = 2;
    private const byte FirstPlace = 1;
    private const int TwoActivePlayers = 2;
    private const short ThirdMoveNumber = 3;
    private const int MoveCount = 18;
    private const int PlayedSeconds = 340;
    private const short InitialElo = 1500;
    private const short FinalElo = 1512;
    private const byte RemainingWalls = 4;
    private const MatchEndReason UnknownEndReason = (MatchEndReason)99;
    private const ParticipationResult UnknownResult = (ParticipationResult)99;

    [Theory]
    [InlineData(MatchEndReason.Goal, EndedMatchReason.Goal)]
    [InlineData(MatchEndReason.Timeout, EndedMatchReason.Timeout)]
    [InlineData(MatchEndReason.Resignation, EndedMatchReason.Resignation)]
    [InlineData(MatchEndReason.Draw, EndedMatchReason.Draw)]
    [InlineData(MatchEndReason.Abandonment, EndedMatchReason.Abandonment)]
    [InlineData(MatchEndReason.Disconnection, EndedMatchReason.Disconnection)]
    public void ToEndedMatchReason_AnyReason_MapsSameReason(MatchEndReason endReason, EndedMatchReason expected)
    {
        var reason = MatchContractTranslator.ToEndedMatchReason(endReason);

        Assert.Equal(expected, reason);
    }

    [Fact]
    public void ToEndedMatchReason_UnknownReason_ThrowsArgumentOutOfRangeException()
    {
        Action translate = () => MatchContractTranslator.ToEndedMatchReason(UnknownEndReason);

        Assert.Throws<ArgumentOutOfRangeException>(translate);
    }

    [Fact]
    public void ToMatchEndedEventArgs_AnyNotification_KeepsTheSummary()
    {
        var notification = new MatchEndedNotification
        {
            MatchId = MatchId,
            EndReason = MatchEndReason.Resignation,
            DecidingTurnOrder = SecondTurn,
            IsRanked = true,
            MoveCount = MoveCount,
            PlayedSeconds = PlayedSeconds,
        };
        EndingSummary expectedEnding = (MatchId, EndedMatchReason.Resignation, SecondTurn, true, MoveCount, PlayedSeconds);

        var ending = MatchContractTranslator.ToMatchEndedEventArgs(notification);

        Assert.Equal(expectedEnding, SummarizeEnding(ending));
    }

    [Fact]
    public void ToMatchEndedEventArgs_NoStandings_HasNoStandings()
    {
        var ending = MatchContractTranslator.ToMatchEndedEventArgs(new MatchEndedNotification());

        Assert.Empty(ending.Standings);
    }

    [Fact]
    public void ToMatchEndedEventArgs_AnyStanding_KeepsTheStanding()
    {
        var notification = new MatchEndedNotification { Standings = [CreateWinnerStanding()] };
        var expectedStanding = new PlayerStanding
        {
            TurnOrder = FirstTurn,
            Result = StandingResult.Won,
            Placement = FirstPlace,
            EndReason = EndedMatchReason.Goal,
            InitialElo = InitialElo,
            FinalElo = FinalElo,
            RemainingWalls = RemainingWalls,
        };

        var ending = MatchContractTranslator.ToMatchEndedEventArgs(notification);

        Assert.Equal(expectedStanding, ending.Standings[0]);
    }

    [Fact]
    public void ToMatchEndedEventArgs_StandingWithoutEndReason_HasNoEndReason()
    {
        var notification = new MatchEndedNotification { Standings = [new MatchStanding()] };

        var ending = MatchContractTranslator.ToMatchEndedEventArgs(notification);

        Assert.Null(ending.Standings[0].EndReason);
    }

    [Theory]
    [InlineData(null, StandingResult.StillPlaying)]
    [InlineData(ParticipationResult.Won, StandingResult.Won)]
    [InlineData(ParticipationResult.Lost, StandingResult.Lost)]
    [InlineData(ParticipationResult.Draw, StandingResult.Draw)]
    public void ToMatchEndedEventArgs_AnyResult_MapsSameResult(ParticipationResult? result, StandingResult expected)
    {
        var notification = new MatchEndedNotification { Standings = [new MatchStanding { Result = result }] };

        var ending = MatchContractTranslator.ToMatchEndedEventArgs(notification);

        Assert.Equal(expected, ending.Standings[0].Result);
    }

    [Fact]
    public void ToMatchEndedEventArgs_UnknownResult_ThrowsArgumentOutOfRangeException()
    {
        var notification = new MatchEndedNotification { Standings = [new MatchStanding { Result = UnknownResult }] };

        Action translate = () => MatchContractTranslator.ToMatchEndedEventArgs(notification);

        Assert.Throws<ArgumentOutOfRangeException>(translate);
    }

    [Fact]
    public void ToParticipationEndedEventArgs_AnyNotification_KeepsTheDeparture()
    {
        ParticipationEndedNotification notification = CreateDepartureNotification();
        DepartureSummary expectedDeparture = (MatchId, EndedMatchReason.Abandonment, SecondTurn, TwoActivePlayers, true);

        var departure = MatchContractTranslator.ToParticipationEndedEventArgs(notification);

        Assert.Equal(expectedDeparture, SummarizeDeparture(departure));
    }

    [Fact]
    public void ToParticipationEndedEventArgs_AnyNotification_KeepsTheProgress()
    {
        ParticipationEndedNotification notification = CreateDepartureNotification();
        ProgressSummary expectedProgress = (FirstTurn, ThirdMoveNumber, MoveCount, PlayedSeconds);

        var departure = MatchContractTranslator.ToParticipationEndedEventArgs(notification);

        Assert.Equal(expectedProgress, SummarizeProgress(departure));
    }

    [Fact]
    public void ToParticipationEndedEventArgs_AnyStanding_KeepsTheStanding()
    {
        ParticipationEndedNotification notification = CreateDepartureNotification();

        var departure = MatchContractTranslator.ToParticipationEndedEventArgs(notification);

        Assert.Equal(FirstPlace, departure.Standings[0].Placement);
    }

    private static MatchStanding CreateWinnerStanding()
    {
        return new MatchStanding
        {
            TurnOrder = FirstTurn,
            Result = ParticipationResult.Won,
            Placement = FirstPlace,
            EndReason = MatchEndReason.Goal,
            InitialElo = InitialElo,
            FinalElo = FinalElo,
            RemainingWalls = RemainingWalls,
        };
    }

    private static ParticipationEndedNotification CreateDepartureNotification()
    {
        return new ParticipationEndedNotification
        {
            MatchId = MatchId,
            EndReason = MatchEndReason.Abandonment,
            DepartingTurnOrder = SecondTurn,
            ActivePlayerCount = TwoActivePlayers,
            IsRanked = true,
            NextTurnOrder = FirstTurn,
            NextMoveNumber = ThirdMoveNumber,
            MoveCount = MoveCount,
            PlayedSeconds = PlayedSeconds,
            Standings = [CreateWinnerStanding()],
        };
    }

    private static EndingSummary SummarizeEnding(MatchEndedEventArgs ending)
    {
        return (
            ending.MatchId,
            ending.EndReason,
            ending.DecidingTurnOrder,
            ending.IsRanked,
            ending.MoveCount,
            ending.PlayedSeconds);
    }

    private static DepartureSummary SummarizeDeparture(ParticipationEndedEventArgs departure)
    {
        return (
            departure.MatchId,
            departure.EndReason,
            departure.DepartingTurnOrder,
            departure.ActivePlayerCount,
            departure.IsRanked);
    }

    private static ProgressSummary SummarizeProgress(ParticipationEndedEventArgs departure)
    {
        return (departure.NextTurnOrder, departure.NextMoveNumber, departure.MoveCount, departure.PlayedSeconds);
    }
}
