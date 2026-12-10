using System;
using Bastion.Domain.Common;
using Bastion.Domain.Matchmaking;

namespace Bastion.Server.Application.Matchmaking.Pool;

public interface IMatchmakingPool
{
    bool TryAdd(MatchSearch matchSearch);

    bool TryRemove(int accountId);

    bool IsSearching(int accountId);

    Lookup<DateTime> FindSearchStart(int accountId);

    bool IsAwaitingPresence(int accountId);

    void ConfirmPresence(int accountId, DateTime now);

    PoolReview Review(DateTime now);
}
