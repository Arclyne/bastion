using System;
using Bastion.Domain.Moderation;
using Xunit;

namespace Bastion.Domain.Tests.Moderation;

public sealed class TestStrikeSanction
{
    private const int AccountId = 9;
    private const int ThirdStrike = 3;

    private static readonly DateTime _now = new DateTime(2026, 11, 30, 18, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ForStrike_FirstStrike_RestrictsTheChat()
    {
        var sanction = Sanction.ForStrike(AccountId, StrikePolicy.FirstStrike, _now);

        Assert.Equal(SanctionScope.Chat, sanction.Scope);
    }

    [Fact]
    public void ForStrike_FirstStrike_EndsInADay()
    {
        var sanction = Sanction.ForStrike(AccountId, StrikePolicy.FirstStrike, _now);

        Assert.Equal(_now.AddHours(24), sanction.EndsAt);
    }

    [Fact]
    public void ForStrike_SecondStrike_SuspendsTheAccount()
    {
        var sanction = Sanction.ForStrike(AccountId, StrikePolicy.SecondStrike, _now);

        Assert.Equal(SanctionScope.Account, sanction.Scope);
    }

    [Fact]
    public void ForStrike_SecondStrike_EndsInAWeek()
    {
        var sanction = Sanction.ForStrike(AccountId, StrikePolicy.SecondStrike, _now);

        Assert.Equal(_now.AddDays(7), sanction.EndsAt);
    }

    [Fact]
    public void ForStrike_ThirdStrike_IsPermanent()
    {
        var sanction = Sanction.ForStrike(AccountId, ThirdStrike, _now);

        Assert.True(sanction.IsPermanent());
    }

    [Fact]
    public void GetStrikeNumber_OneSanctionReceived_ReturnsTwo()
    {
        int strikeNumber = StrikePolicy.GetStrikeNumber(1);

        Assert.Equal(StrikePolicy.SecondStrike, strikeNumber);
    }
}
