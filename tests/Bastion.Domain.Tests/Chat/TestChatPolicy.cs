using Bastion.Domain.Chat;
using Xunit;

namespace Bastion.Domain.Tests.Chat;

public sealed class TestChatPolicy
{
    private const char FillerCharacter = 'a';

    [Theory]
    [InlineData("hello")]
    [InlineData("  hello  ")]
    [InlineData("¿Otra partida? ¡Qué peón, Ñandú!")]
    public void IsValidMessage_ValidMessage_ReturnsTrue(string text)
    {
        bool isValidMessage = ChatPolicy.IsValidMessage(text);

        Assert.True(isValidMessage);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void IsValidMessage_InvalidMessage_ReturnsFalse(string? text)
    {
        bool isValidMessage = ChatPolicy.IsValidMessage(text);

        Assert.False(isValidMessage);
    }

    [Fact]
    public void IsValidMessage_MaximumLength_ReturnsTrue()
    {
        string text = new(FillerCharacter, ChatPolicy.MaximumMessageLength);

        bool isValidMessage = ChatPolicy.IsValidMessage(text);

        Assert.True(isValidMessage);
    }

    [Fact]
    public void IsValidMessage_AboveMaximumLength_ReturnsFalse()
    {
        const int TooLongLength = ChatPolicy.MaximumMessageLength + 1;
        string text = new(FillerCharacter, TooLongLength);

        bool isValidMessage = ChatPolicy.IsValidMessage(text);

        Assert.False(isValidMessage);
    }
}
