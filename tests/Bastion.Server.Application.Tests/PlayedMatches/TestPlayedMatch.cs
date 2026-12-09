using System;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Server.Application.PlayedMatches;
using Bastion.Server.Application.Tests.GameModes;
using Xunit;

namespace Bastion.Server.Application.Tests.PlayedMatches;

public sealed class TestPlayedMatch
{
    private const int FirstAccountId = 3;
    private const int SecondAccountId = 6;
    private const int ThirdAccountId = 7;
    private const int FourthAccountId = 8;
    private const short StartingElo = 1000;
    private const byte ClockMinutes = 5;

    private static readonly DateTime _startedAt = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _disconnectedAt = new(2026, 12, 9, 18, 1, 0, DateTimeKind.Utc);
    private static readonly DateTime _fullDelayAway = _disconnectedAt + MatchConnectionPolicy.ReturnDelay;
    private static readonly DateTime _abandonedAt = new(2026, 12, 9, 18, 3, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(SecondAccountId, MatchEndReason.Disconnection)]
    [InlineData(FourthAccountId, MatchEndReason.Abandonment)]
    [InlineData(FirstAccountId, MatchEndReason.Abandonment)]
    public void FindOwnEndReason_FourPlayersEndedInDifferentWays_ReturnsTheOwnEndOrElseTheMatchEnd(
        int accountId,
        MatchEndReason expectedEndReason)
    {
        Match match = FinishFourPlayerMatchAfterSecondDisconnected();
        PlayedMatch playedMatch = CreatePlayedMatch(match, accountId);

        MatchEndReason endReason = playedMatch.FindOwnEndReason();

        Assert.Equal(expectedEndReason, endReason);
    }

    [Fact]
    public void FindOwnEndReason_PlayerWhoLeftWhileOthersPlay_ReturnsTheOwnEnd()
    {
        Match match = StartFourPlayerMatch();
        match.Abandon(ThirdAccountId, _abandonedAt);
        PlayedMatch playedMatch = CreatePlayedMatch(match, ThirdAccountId);

        MatchEndReason endReason = playedMatch.FindOwnEndReason();

        Assert.Equal(MatchEndReason.Abandonment, endReason);
    }

    [Fact]
    public void FindOwnEndReason_PlayerStillPlaying_ThrowsInvalidOperationException()
    {
        Match match = StartFourPlayerMatch();
        match.Abandon(ThirdAccountId, _abandonedAt);
        PlayedMatch playedMatch = CreatePlayedMatch(match, FirstAccountId);

        Action find = () => playedMatch.FindOwnEndReason();

        Assert.Throws<InvalidOperationException>(find);
    }

    private static PlayedMatch CreatePlayedMatch(Match match, int accountId)
    {
        Participation ownParticipation = match.GetParticipation(accountId);
        return new PlayedMatch(match, ownParticipation, []);
    }

    private static Match FinishFourPlayerMatchAfterSecondDisconnected()
    {
        Match match = StartFourPlayerMatch();
        match.Disconnect(SecondAccountId, _disconnectedAt);
        GameMode fourPlayerMode = GameModeSampleFactory.CreateFourPlayers();
        match.ResolveAbsence(_fullDelayAway, fourPlayerMode.BoardSize);
        match.Abandon(FourthAccountId, _abandonedAt);
        match.Abandon(ThirdAccountId, _abandonedAt);
        return match;
    }

    private static Match StartFourPlayerMatch()
    {
        GameMode fourPlayerMode = GameModeSampleFactory.CreateFourPlayers();
        var format = new MatchFormat(fourPlayerMode, ClockMinutes);
        MatchEntrant[] entrants =
        [
            new(FirstAccountId, StartingElo),
            new(SecondAccountId, StartingElo),
            new(ThirdAccountId, StartingElo),
            new(FourthAccountId, StartingElo),
        ];
        return Match.StartRanked(format, entrants, _startedAt);
    }
}
