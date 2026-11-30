using System;
using Bastion.Client.Networking.Reports;

namespace Bastion.Client.Networking.Notifications;

public sealed class SanctionAppliedEventArgs : EventArgs
{
    public SanctionAppliedEventArgs(SanctionReach reach, DateTime? endsAt)
    {
        Reach = reach;
        EndsAt = endsAt;
    }

    public SanctionReach Reach { get; }

    public DateTime? EndsAt { get; }
}
