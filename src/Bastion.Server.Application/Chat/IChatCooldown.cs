using System;

namespace Bastion.Server.Application.Chat;

public interface IChatCooldown
{
    bool TryAllowMessage(int accountId, DateTime now);
}
