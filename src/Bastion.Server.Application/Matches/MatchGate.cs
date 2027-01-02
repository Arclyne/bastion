using System;
using System.Collections.Concurrent;
using System.Threading;
using Bastion.Domain.Common;
using Bastion.Server.Application.Matches.Closure;

namespace Bastion.Server.Application.Matches;

public sealed class MatchGate : IMatchGate
{
    private const string NotRecoveredMessage =
        "The matches in progress have not been picked up after the restart of the server yet.";

    private readonly ConcurrentDictionary<int, Lock> _locksByMatchId = new();
    private readonly IMatchClosureStore _closureStore;
    private volatile bool _isClosed;

    public MatchGate(IMatchClosureStore closureStore)
    {
        ArgumentNullException.ThrowIfNull(closureStore);

        _closureStore = closureStore;
    }

    public bool IsClosed => _isClosed;

    public void Close()
    {
        _isClosed = true;
    }

    public void Open()
    {
        _isClosed = false;
    }

    public TResult Run<TResult>(int matchId, Func<TResult> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        Lock matchLock = _locksByMatchId.GetOrAdd(matchId, CreateLock);
        lock (matchLock)
        {
            EnsureOpen();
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

    private static Lock CreateLock(int matchId)
    {
        return new Lock();
    }

    private static bool CompleteOperation(Action operation)
    {
        operation();
        return true;
    }

    private void EnsureOpen()
    {
        if (_isClosed)
        {
            throw new MatchRepositoryException(NotRecoveredMessage);
        }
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
