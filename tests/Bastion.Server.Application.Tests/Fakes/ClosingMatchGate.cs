using System;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Closure;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class ClosingMatchGate : IMatchGate
{
    private readonly string _incidentId;

    public ClosingMatchGate(string incidentId)
    {
        _incidentId = incidentId;
    }

    public bool HasPendingClosure(int matchId)
    {
        return false;
    }

    public void Run(int matchId, Action operation)
    {
        throw new MatchClosurePendingException(_incidentId);
    }

    public TResult Run<TResult>(int matchId, Func<TResult> operation)
    {
        throw new MatchClosurePendingException(_incidentId);
    }
}
