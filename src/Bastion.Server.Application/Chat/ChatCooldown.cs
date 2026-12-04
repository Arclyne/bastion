using System;
using System.Collections.Generic;
using System.Threading;
using Bastion.Domain.Chat;

namespace Bastion.Server.Application.Chat;

public sealed class ChatCooldown : IChatCooldown
{
    private readonly Lock _cooldownLock = new();
    private readonly Dictionary<int, DateTime> _lastMessageTimesByAccountId = [];

    public bool TryStartCooldown(int accountId, DateTime now)
    {
        lock (_cooldownLock)
        {
            if (IsCoolingDown(accountId, now))
            {
                return false;
            }

            _lastMessageTimesByAccountId[accountId] = now;
            return true;
        }
    }

    private bool IsCoolingDown(int accountId, DateTime now)
    {
        bool hasSentMessage = _lastMessageTimesByAccountId.TryGetValue(accountId, out DateTime lastMessageAt);
        if (!hasSentMessage)
        {
            return false;
        }

        DateTime cooldownEnd = lastMessageAt.AddSeconds(ChatPolicy.MessageCooldownSeconds);
        return now < cooldownEnd;
    }
}
