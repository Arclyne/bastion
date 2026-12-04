using System;

namespace Bastion.Server.Application.Chat;

public interface IChatCooldown
{
    bool TryStartCooldown(int accountId, DateTime now);
}
