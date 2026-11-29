using System;

namespace Bastion.Client.Networking.Ranking;

public sealed class RankingRejectedException : Exception
{
    public RankingRejectedException(RankingRejection rejection, Exception innerException)
        : base($"The ranking request was rejected. Rejection={rejection}", innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);

        Rejection = rejection;
    }

    public RankingRejection Rejection { get; }
}
