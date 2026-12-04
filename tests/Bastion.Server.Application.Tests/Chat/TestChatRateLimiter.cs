using System;
using Bastion.Domain.Chat;
using Bastion.Server.Application.Chat;
using Xunit;

namespace Bastion.Server.Application.Tests.Chat;

public sealed class TestChatRateLimiter
{
    private const int AccountId = 4;
    private const int OtherAccountId = 5;
    private const long OneTick = 1;
    private const int RejectedAttemptCount = 10;

    private static readonly DateTime _now = new(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _firstRefill = _now.AddSeconds(ChatPolicy.MessageRefillSeconds);

    private static readonly DateTime _fullRefill = _now.AddSeconds(
        ChatPolicy.MessageRefillSeconds * ChatPolicy.MessageBurstSize);

    private readonly ChatRateLimiter _rateLimiter = new();

    [Fact]
    public void TryAllowMessage_FirstMessage_ReturnsTrue()
    {
        bool isAllowed = _rateLimiter.TryAllowMessage(AccountId, _now);

        Assert.True(isAllowed);
    }

    [Fact]
    public void TryAllowMessage_LastMessageOfBurst_ReturnsTrue()
    {
        SendAllButOneOfBurst(AccountId, _now);

        bool isAllowed = _rateLimiter.TryAllowMessage(AccountId, _now);

        Assert.True(isAllowed);
    }

    [Fact]
    public void TryAllowMessage_AfterFullBurst_ReturnsFalse()
    {
        SendFullBurst(AccountId, _now);

        bool isAllowed = _rateLimiter.TryAllowMessage(AccountId, _now);

        Assert.False(isAllowed);
    }

    [Fact]
    public void TryAllowMessage_AfterFullBurstJustBeforeRefill_ReturnsFalse()
    {
        SendFullBurst(AccountId, _now);
        DateTime justBeforeRefill = _firstRefill.AddTicks(-OneTick);

        bool isAllowed = _rateLimiter.TryAllowMessage(AccountId, justBeforeRefill);

        Assert.False(isAllowed);
    }

    [Fact]
    public void TryAllowMessage_AfterFullBurstAtRefill_ReturnsTrue()
    {
        SendFullBurst(AccountId, _now);

        bool isAllowed = _rateLimiter.TryAllowMessage(AccountId, _firstRefill);

        Assert.True(isAllowed);
    }

    [Fact]
    public void TryAllowMessage_AfterRefillUsed_ReturnsFalse()
    {
        SendFullBurst(AccountId, _now);
        _rateLimiter.TryAllowMessage(AccountId, _firstRefill);

        bool isAllowed = _rateLimiter.TryAllowMessage(AccountId, _firstRefill);

        Assert.False(isAllowed);
    }

    [Fact]
    public void TryAllowMessage_RejectedAttemptsBeforeRefill_DoNotDelayRefill()
    {
        SendFullBurst(AccountId, _now);
        for (int attempt = 0; attempt < RejectedAttemptCount; attempt++)
        {
            _rateLimiter.TryAllowMessage(AccountId, _now);
        }

        bool isAllowed = _rateLimiter.TryAllowMessage(AccountId, _firstRefill);

        Assert.True(isAllowed);
    }

    [Fact]
    public void TryAllowMessage_FullBurstAfterFullRefill_AllowsLastMessage()
    {
        SendFullBurst(AccountId, _now);
        SendAllButOneOfBurst(AccountId, _fullRefill);

        bool isAllowed = _rateLimiter.TryAllowMessage(AccountId, _fullRefill);

        Assert.True(isAllowed);
    }

    [Fact]
    public void TryAllowMessage_OtherAccountAfterFullBurst_ReturnsTrue()
    {
        SendFullBurst(AccountId, _now);

        bool isAllowed = _rateLimiter.TryAllowMessage(OtherAccountId, _now);

        Assert.True(isAllowed);
    }

    private void SendFullBurst(int accountId, DateTime sentAt)
    {
        SendAllButOneOfBurst(accountId, sentAt);
        _rateLimiter.TryAllowMessage(accountId, sentAt);
    }

    private void SendAllButOneOfBurst(int accountId, DateTime sentAt)
    {
        for (int message = 1; message < ChatPolicy.MessageBurstSize; message++)
        {
            _rateLimiter.TryAllowMessage(accountId, sentAt);
        }
    }
}
