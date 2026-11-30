using System;
using Bastion.Client.Networking.MatchHistory;
using Bastion.Contracts.MatchHistory;
using Xunit;

namespace Bastion.Client.Tests.MatchHistory;

public sealed class TestMatchHistoryContractTranslator
{
    private const MatchHistoryRejectionReason UnknownReason = (MatchHistoryRejectionReason)99;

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
}
