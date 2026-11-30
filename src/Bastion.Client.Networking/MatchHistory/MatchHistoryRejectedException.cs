using System;

namespace Bastion.Client.Networking.MatchHistory;

public sealed class MatchHistoryRejectedException : Exception
{
    public MatchHistoryRejectedException(MatchHistoryRejection rejection, Exception innerException)
        : base($"The match history request was rejected. Rejection={rejection}", innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);

        Rejection = rejection;
    }

    public MatchHistoryRejection Rejection { get; }
}
