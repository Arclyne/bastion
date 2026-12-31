using Bastion.Domain.Accounts;
using Xunit;

namespace Bastion.Domain.Tests.Accounts;

public sealed class TestPasswordPolicy
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";
    private const string StrongPassword = "High-Tower9";
    private const string SevenCharacterPassword = "Tower-9";
    private const string UppercaseNicknamePassword = "MARTA_MUROS9";
    private const string UppercaseEmailPassword = "MARTA@EXAMPLE.COM9";

    [Theory]
    [InlineData("High-Tower9")]
    [InlineData("hightower9!")]
    [InlineData("HIGH-TOWER9")]
    public void FindShortfalls_ThreeGroupsAndEightCharacters_ReturnsNone(string password)
    {
        PasswordShortfalls shortfalls = PasswordPolicy.FindShortfalls(password, Nickname, Email);

        Assert.Equal(PasswordShortfalls.None, shortfalls);
    }

    [Fact]
    public void FindShortfalls_SevenCharacters_ReturnsTooShort()
    {
        PasswordShortfalls shortfalls = PasswordPolicy.FindShortfalls(SevenCharacterPassword, Nickname, Email);

        Assert.Equal(PasswordShortfalls.TooShort, shortfalls);
    }

    [Theory]
    [InlineData("hightower99")]
    [InlineData("high tower 99")]
    public void FindShortfalls_TwoGroups_ReturnsTooFewCharacterGroups(string password)
    {
        PasswordShortfalls shortfalls = PasswordPolicy.FindShortfalls(password, Nickname, Email);

        Assert.Equal(PasswordShortfalls.TooFewCharacterGroups, shortfalls);
    }

    [Fact]
    public void FindShortfalls_NicknameInAnotherCase_ReturnsContainsNickname()
    {
        PasswordShortfalls shortfalls = PasswordPolicy.FindShortfalls(UppercaseNicknamePassword, Nickname, Email);

        Assert.Equal(PasswordShortfalls.ContainsNickname, shortfalls);
    }

    [Fact]
    public void FindShortfalls_EmailInAnotherCase_ReturnsContainsEmail()
    {
        PasswordShortfalls shortfalls = PasswordPolicy.FindShortfalls(UppercaseEmailPassword, Nickname, Email);

        Assert.Equal(PasswordShortfalls.ContainsEmail, shortfalls);
    }

    [Fact]
    public void FindShortfalls_EmptyNickname_DoesNotReportNickname()
    {
        PasswordShortfalls shortfalls = PasswordPolicy.FindShortfalls(StrongPassword, string.Empty, Email);

        Assert.Equal(PasswordShortfalls.None, shortfalls);
    }
}
