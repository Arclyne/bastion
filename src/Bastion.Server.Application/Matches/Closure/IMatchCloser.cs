using System;
using Bastion.Domain.Matches;

namespace Bastion.Server.Application.Matches.Closure;

public interface IMatchCloser
{
    void CloseAfterMove(Match finishedMatch, int decidingAccountId, DateTime now);

    void CloseWithoutMove(Match finishedMatch, int decidingAccountId, DateTime now);

    void CompleteClosure(MatchEnding ending);

    void AnnounceEnd(Match finishedMatch, int decidingAccountId);

    void AnnounceDeparture(Match match, int departingAccountId, DateTime now);

    void SettleOverdue(Match match, DateTime now);

    void ExpireOverdueClock(Match match, DateTime now);

    void ExpireClock(Match match, DateTime now);

    void ResolveAbsence(Match match, DateTime now);

    MatchEndNotice DescribeEnd(Match finishedMatch, int decidingAccountId);

    ParticipationEndNotice DescribeDeparture(Match match, int departingAccountId, DateTime now);
}
