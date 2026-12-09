using System;
using Bastion.Client.Networking.Matches;
using Bastion.Contracts.Matches;
using Xunit;

namespace Bastion.Client.Tests.Matches;

public sealed class TestMatchContractTranslator
{
    private const MatchEndReason UnknownEndReason = (MatchEndReason)99;

    [Theory]
    [InlineData(MatchEndReason.Goal, EndedMatchReason.Goal)]
    [InlineData(MatchEndReason.Timeout, EndedMatchReason.Timeout)]
    [InlineData(MatchEndReason.Resignation, EndedMatchReason.Resignation)]
    [InlineData(MatchEndReason.Draw, EndedMatchReason.Draw)]
    [InlineData(MatchEndReason.Abandonment, EndedMatchReason.Abandonment)]
    [InlineData(MatchEndReason.Disconnection, EndedMatchReason.Disconnection)]
    public void ToEndedMatchReason_KnownEndReason_MapsEndedMatchReason(
        MatchEndReason endReason,
        EndedMatchReason expected)
    {
        var endedMatchReason = MatchContractTranslator.ToEndedMatchReason(endReason);

        Assert.Equal(expected, endedMatchReason);
    }

    [Fact]
    public void ToEndedMatchReason_UnknownEndReason_ThrowsArgumentOutOfRangeException()
    {
        Action translate = () => MatchContractTranslator.ToEndedMatchReason(UnknownEndReason);

        Assert.Throws<ArgumentOutOfRangeException>(translate);
    }
}
