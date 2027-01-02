using System;
using Bastion.Domain.Common;
using Bastion.Domain.Matchmaking;

namespace Bastion.Server.Application.Matchmaking.Pool;

public interface IMatchmakingPool
{
    void Place(MatchSearch matchSearch);

    bool TryRemove(int accountId);

    bool IsSearching(int accountId);

    Lookup<DateTime> FindSearchStart(int accountId);

    bool IsAwaitingPresence(int accountId);

    void ConfirmPresence(int accountId, DateTime now);

    PoolReview Review(DateTime now);

    bool IsStillPaired(MatchPairing pairing);

    void Complete(MatchPairing pairing);

    void Release(MatchPairing pairing);

    void UndoPairing(MatchPairing pairing);
}
