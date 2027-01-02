using System;
using Bastion.Server.Application.Matches;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeMatchGate : IMatchGate
{
    private const int NoMatchId = 0;

    public int ReceivedMatchId { get; private set; } = NoMatchId;

    public int RunCallCount { get; private set; }

    public bool IsClosed => false;

    public void Close()
    {
        throw FakeUnsupportedCall.Create(nameof(Close));
    }

    public void Open()
    {
        throw FakeUnsupportedCall.Create(nameof(Open));
    }

    public TResult Run<TResult>(int matchId, Func<TResult> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        RunCallCount++;
        ReceivedMatchId = matchId;
        return operation();
    }

    public void Run(int matchId, Action operation)
    {
        throw FakeUnsupportedCall.Create(nameof(Run));
    }

    public bool HasPendingClosure(int matchId)
    {
        throw FakeUnsupportedCall.Create(nameof(HasPendingClosure));
    }
}
