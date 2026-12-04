using System;

namespace Bastion.Server.Application.Chat;

public interface IChatRateLimiter
{
    bool TryAllowMessage(int accountId, DateTime now);
}
