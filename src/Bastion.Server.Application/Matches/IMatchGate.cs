using System;

namespace Bastion.Server.Application.Matches;

public interface IMatchGate
{
    bool IsClosed { get; }

    void Close();

    void Open();

    TResult Run<TResult>(int matchId, Func<TResult> operation);

    void Run(int matchId, Action operation);

    bool HasPendingClosure(int matchId);
}
