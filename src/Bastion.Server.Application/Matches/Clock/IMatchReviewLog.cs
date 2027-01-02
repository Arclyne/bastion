using System;

namespace Bastion.Server.Application.Matches.Clock;

public interface IMatchReviewLog
{
    void RecordReview(DateTime reviewedAt);

    bool HasFallenBehind(DateTime now);
}
