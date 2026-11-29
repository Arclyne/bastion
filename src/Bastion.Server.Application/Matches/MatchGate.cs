using System;
using System.Collections.Concurrent;
using Bastion.Domain.Common;

namespace Bastion.Server.Application.Matches;

public sealed class MatchGate : IMatchGate
{
    private readonly ConcurrentDictionary<int, object> _locksByMatchId = new ConcurrentDictionary<int, object>();
    private readonly IMatchClosureStore _closureStore;

    public MatchGate(IMatchClosureStore closureStore)
    {
        ArgumentNullException.ThrowIfNull(closureStore);

        _closureStore = closureStore;
    }

    public TResult Run<TResult>(int matchId, Func<TResult> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        object matchLock = _locksByMatchId.GetOrAdd(matchId, CreateLock);
        lock (matchLock)
        {
            EnsureNoPendingClosure(matchId);
            return operation();
        }
    }

    public void Run(int matchId, Action operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        Func<bool> completeOperation = () => CompleteOperation(operation);
        Run(matchId, completeOperation);
    }

    public bool HasPendingClosure(int matchId)
    {
        Lookup<PendingMatchClosure> foundClosure = _closureStore.Find(matchId);
        return foundClosure.IsFound;
    }

    private static object CreateLock(int matchId)
    {
        return new object();
    }

    private static bool CompleteOperation(Action operation)
    {
        operation();
        return true;
    }

    private void EnsureNoPendingClosure(int matchId)
    {
        Lookup<PendingMatchClosure> foundClosure = _closureStore.Find(matchId);
        if (!foundClosure.IsFound)
        {
            return;
        }

        PendingMatchClosure pendingClosure = foundClosure.GetValue();
        throw new MatchClosurePendingException(pendingClosure.IncidentId);
    }
}
