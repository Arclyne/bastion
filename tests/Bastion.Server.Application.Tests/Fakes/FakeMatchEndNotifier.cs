using System.Collections.Generic;
using Bastion.Server.Application.Matches.Closure;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeMatchEndNotifier : IMatchEndNotifier
{
    public FakeMatchEndNotifier()
    {
        NotifiedParticipationEnds = [];
        NotifiedMatchEnds = [];
    }

    public List<NotifiedParticipationEnd> NotifiedParticipationEnds { get; }

    public List<NotifiedMatchEnd> NotifiedMatchEnds { get; }

    public void NotifyParticipationEnded(
        int matchId,
        IReadOnlyCollection<int> recipientAccountIds,
        ParticipationEndNotice notice)
    {
        var notifiedEnd = new NotifiedParticipationEnd(recipientAccountIds, notice);
        NotifiedParticipationEnds.Add(notifiedEnd);
    }

    public void NotifyMatchEnded(int matchId, IReadOnlyCollection<int> recipientAccountIds, MatchEndNotice notice)
    {
        var notifiedEnd = new NotifiedMatchEnd(recipientAccountIds, notice);
        NotifiedMatchEnds.Add(notifiedEnd);
    }
}
