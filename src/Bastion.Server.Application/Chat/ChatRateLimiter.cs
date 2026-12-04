using System;
using System.Collections.Generic;
using System.Threading;
using Bastion.Domain.Chat;

namespace Bastion.Server.Application.Chat;

public sealed class ChatRateLimiter : IChatRateLimiter
{
    private static readonly TimeSpan _refillInterval = TimeSpan.FromSeconds(ChatPolicy.MessageRefillSeconds);
    private static readonly TimeSpan _burstAllowance = _refillInterval * (ChatPolicy.MessageBurstSize - 1);

    private readonly Lock _rateLimitLock = new();
    private readonly Dictionary<int, DateTime> _fullBucketTimesByAccountId = [];

    public bool TryAllowMessage(int accountId, DateTime now)
    {
        lock (_rateLimitLock)
        {
            DateTime fullBucketAt = FindFullBucketTime(accountId, now);
            if (fullBucketAt - now > _burstAllowance)
            {
                return false;
            }

            _fullBucketTimesByAccountId[accountId] = fullBucketAt + _refillInterval;
            return true;
        }
    }

    private DateTime FindFullBucketTime(int accountId, DateTime now)
    {
        bool hasSentMessage = _fullBucketTimesByAccountId.TryGetValue(accountId, out DateTime fullBucketAt);
        if (!hasSentMessage || fullBucketAt < now)
        {
            return now;
        }

        return fullBucketAt;
    }
}
