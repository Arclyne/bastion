using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Common;

namespace Bastion.Server.Application.Matches;

public sealed class MatchClosureStore : IMatchClosureStore
{
    private readonly object _closuresLock = new object();
    private readonly Dictionary<int, PendingMatchClosure> _closuresByMatchId = [];

    public void Keep(PendingMatchClosure pendingClosure)
    {
        ArgumentNullException.ThrowIfNull(pendingClosure);

        int matchId = pendingClosure.Ending.FinishedMatch.MatchId;
        lock (_closuresLock)
        {
            _closuresByMatchId[matchId] = pendingClosure;
        }
    }

    public Lookup<PendingMatchClosure> Find(int matchId)
    {
        lock (_closuresLock)
        {
            PendingMatchClosure? pendingClosure = _closuresByMatchId.GetValueOrDefault(matchId);
            return Lookup.FromNullable(pendingClosure, $"MatchId={matchId}");
        }
    }

    public IReadOnlyList<PendingMatchClosure> ListDue(DateTime now)
    {
        lock (_closuresLock)
        {
            IEnumerable<PendingMatchClosure> dueClosures = _closuresByMatchId.Values
                .Where(pendingClosure => pendingClosure.NextAttemptAt <= now);
            return [.. dueClosures];
        }
    }

    public void Remove(int matchId)
    {
        lock (_closuresLock)
        {
            _closuresByMatchId.Remove(matchId);
        }
    }
}
