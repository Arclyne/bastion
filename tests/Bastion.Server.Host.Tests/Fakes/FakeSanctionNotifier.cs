using Bastion.Domain.Moderation;
using Bastion.Server.Application.Moderation;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeSanctionNotifier : ISanctionNotifier
{
    private const int NoAccountId = 0;

    public Sanction ReceivedSanction { get; private set; } = new(NoAccountId, SanctionScope.Chat, endsAt: null);

    public int CallCount { get; private set; }

    public void NotifySanctionApplied(Sanction sanction)
    {
        CallCount++;
        ReceivedSanction = sanction;
    }
}
