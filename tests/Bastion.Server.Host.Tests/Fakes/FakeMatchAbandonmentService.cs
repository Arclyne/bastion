using System;
using Bastion.Domain.Matches;
using Bastion.Server.Application.Matches.Abandonment;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeMatchAbandonmentService : IMatchAbandonmentService
{
    private const int NoAccountId = 0;

    public Exception? Failure { get; set; }

    public int ReceivedAccountId { get; private set; } = NoAccountId;

    public DateTime ReceivedNow { get; private set; }

    public int SanctionCallCount { get; private set; }

    public void AbandonMatch(string sessionToken, int matchId, DateTime now)
    {
        throw FakeUnsupportedCall.Create(nameof(AbandonMatch));
    }

    public void AbandonForSanction(int accountId, DateTime now)
    {
        SanctionCallCount++;
        ReceivedAccountId = accountId;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }

    public AbandonmentPreview PreviewAbandonment(string sessionToken, int matchId, DateTime now)
    {
        throw FakeUnsupportedCall.Create(nameof(PreviewAbandonment));
    }
}
