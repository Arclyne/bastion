using System;

namespace Bastion.Server.Application.Matchmaking.Pool;

public interface IMatchmakingDispatcher
{
    void ReviewAndNotify(DateTime now);
}
