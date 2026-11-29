using System;

namespace Bastion.Server.Application.Ranking;

public sealed class RankingRejectedException : Exception
{
    public RankingRejectedException(RankingRejection rejection)
        : base($"The ranking request was rejected. Rejection={rejection}")
    {
        Rejection = rejection;
    }

    public RankingRejection Rejection { get; }
}
