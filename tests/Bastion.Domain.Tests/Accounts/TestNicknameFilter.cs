using Bastion.Domain.Accounts;
using Xunit;

namespace Bastion.Domain.Tests.Accounts;

public sealed class TestNicknameFilter
{
    private static readonly string[] _bannedTerms = ["tonto", "admin", "moderador", "sabandija", "burro", "mono"];

    [Theory]
    [InlineData("tonto")]
    [InlineData("ToNtO")]
    [InlineData("tonto_99")]
    [InlineData("SoyTonto")]
    [InlineData("AdminBastion")]
    [InlineData("t0nt0")]
    [InlineData("70n70")]
    [InlineData("4dm1n7")]
    [InlineData("m0d3rad0r")]
    [InlineData("5a8andija")]
    [InlineData("soyt0nt0")]
    [InlineData("soytónto")]
    [InlineData("SOYTONTO")]
    [InlineData("xXtontoXx")]
    [InlineData("soytoonto")]
    [InlineData("AdMin1")]
    [InlineData("t_o_n_t_o")]
    [InlineData("soy_tt_o_n_t_o")]
    [InlineData("administrador")]
    [InlineData("soyburro")]
    [InlineData("MoNo")]
    [InlineData("SoyMono")]
    [InlineData("badmintonadmin")]
    public void HasBannedTerm_NicknameWithTheWord_ReturnsTrue(string nickname)
    {
        bool hasBannedTerm = NicknameFilter.HasBannedTerm(nickname, _bannedTerms);

        Assert.True(hasBannedTerm);
    }

    [Theory]
    [InlineData("marta_muros")]
    [InlineData("MarTaMuros")]
    [InlineData("badminton")]
    [InlineData("B4dm1nt0n")]
    [InlineData("adbadmintonmin")]
    [InlineData("SquadMiner")]
    [InlineData("OvidioTorres")]
    [InlineData("T0r0nt0")]
    [InlineData("Buro7")]
    [InlineData("Monopolio")]
    public void HasBannedTerm_NicknameWithoutTheWord_ReturnsFalse(string nickname)
    {
        bool hasBannedTerm = NicknameFilter.HasBannedTerm(nickname, _bannedTerms);

        Assert.False(hasBannedTerm);
    }
}
