using System;
using System.Collections.Generic;
using Bastion.Domain.Common;

namespace Bastion.Server.Application.Matches.Closure;

public interface IMatchClosureStore
{
    void Keep(PendingMatchClosure pendingClosure);

    Lookup<PendingMatchClosure> Find(int matchId);

    IReadOnlyList<PendingMatchClosure> ListDue(DateTime now);

    void Remove(int matchId);
}
